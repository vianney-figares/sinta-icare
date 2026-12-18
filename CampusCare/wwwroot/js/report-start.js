"use strict";

document.addEventListener("DOMContentLoaded", function () {

    // --------------------------------------------------
    // SHARED ELEMENTS
    // --------------------------------------------------

    /** @type {HTMLFormElement | null} */
    const form = document.querySelector(".report-form");

    if (!form) return;

    /** @type {HTMLInputElement | null} */
    const tokenInput = form.querySelector(
        'input[name="__RequestVerificationToken"]'
    );

    if (!tokenInput) return;

    const token = tokenInput.value;

    // --------------------------------------------------
    // PHOTO UPLOAD AND PREVIEW
    // --------------------------------------------------

    /** @type {HTMLInputElement | null} */
    const photoInput = document.getElementById("Photos");

    /** @type {HTMLDivElement | null} */
    const photoPreview = document.getElementById("photoPreview");

    /** @type {HTMLElement | null} */
    const photoUploadText = document.getElementById("photoUploadText");

    /** @type {HTMLElement | null} */
    const photoStatus = document.getElementById("photoUploadStatus");

    /** @type {Window & { reportDraftPhotoPaths?: string[] }} */
    const appWindow = window;

    /** @type {string[]} */
    let savedPhotos = Array.isArray(appWindow.reportDraftPhotoPaths)
        ? appWindow.reportDraftPhotoPaths
        : [];

    let isUploading = false;

    const allowedExtensions = ["jpg", "jpeg", "png", "webp"];

    function updatePhotoText() {
        if (!photoUploadText) return;

        photoUploadText.textContent =
            savedPhotos.length + " of 5 photo(s) added";
    }

    function renderPhotos() {
        if (!photoPreview) return;

        photoPreview.innerHTML = "";

        savedPhotos.forEach(function (path) {

            const container = document.createElement("div");
            container.className = "photo-preview-item";

            const image = document.createElement("img");
            image.src = path;
            image.alt = "Report photo";
            image.className = "photo-preview-image";

            const removeButton = document.createElement("button");
            removeButton.type = "button";
            removeButton.textContent = "Remove";
            removeButton.className = "photo-remove-button";

            removeButton.addEventListener("click", async function () {

                if (isUploading || !photoStatus) return;

                removeButton.disabled = true;
                photoStatus.textContent = "Removing photo...";

                try {
                    const response = await fetch(
                        "/Reports/RemoveDraftPhoto",
                        {
                            method: "POST",
                            headers: {
                                "Content-Type": "application/json",
                                "RequestVerificationToken": token
                            },
                            body: JSON.stringify(path)
                        }
                    );

                    if (!response.ok) {
                        throw new Error("Could not remove photo.");
                    }

                    /** @type {{ photoPaths?: string[] }} */
                    const result = await response.json();

                    if (Array.isArray(result.photoPaths)) {
                        savedPhotos = result.photoPaths;
                    } else {
                        savedPhotos = savedPhotos.filter(
                            function (photoPath) {
                                return photoPath !== path;
                            }
                        );
                    }

                    renderPhotos();
                    photoStatus.textContent = "Photo removed.";

                } catch (error) {
                    console.error(error);
                    removeButton.disabled = false;

                    photoStatus.textContent =
                        "Unable to remove photo. Please try again.";
                }
            });

            container.appendChild(image);
            container.appendChild(removeButton);
            photoPreview.appendChild(container);
        });

        updatePhotoText();
    }

    if (photoInput && photoPreview && photoUploadText && photoStatus) {

        photoInput.addEventListener("change", async function () {

            const files = Array.from(photoInput.files ?? []);

            if (savedPhotos.length + files.length > 5) {
                alert("You can only upload a maximum of 5 photos.");
                photoInput.value = "";
                return;
            }

            if (files.length === 0) return;

            isUploading = true;

            try {
                for (const file of files) {

                    const extension = file.name
                        .split(".")
                        .pop()
                        ?.toLowerCase() ?? "";

                    if (!allowedExtensions.includes(extension)) {
                        alert(
                            "Only JPG, JPEG, PNG, and WEBP photos are allowed."
                        );
                        continue;
                    }

                    if (file.size === 0 || file.size > 5 * 1024 * 1024) {
                        alert("Each photo must be smaller than 5 MB.");
                        continue;
                    }

                    const formData = new FormData();
                    formData.append("photo", file);

                    photoStatus.textContent =
                        "Uploading " + file.name + "...";

                    const response = await fetch(
                        "/Reports/UploadDraftPhoto",
                        {
                            method: "POST",
                            headers: {
                                "RequestVerificationToken": token
                            },
                            body: formData
                        }
                    );

                    /** @type {{ photoPaths?: string[], message?: string }} */
                    const result = await response.json();

                    if (!response.ok) {
                        throw new Error(
                            result.message || "Photo upload failed."
                        );
                    }

                    if (!Array.isArray(result.photoPaths)) {
                        throw new Error(
                            "The server returned an invalid photo response."
                        );
                    }

                    savedPhotos = result.photoPaths;

                    renderPhotos();

                    photoStatus.textContent =
                        "Photo uploaded successfully.";
                }

            } catch (error) {
                console.error("Photo upload error:", error);

                photoStatus.textContent =
                    error instanceof Error
                        ? error.message
                        : "Photo upload failed.";

            } finally {
                isUploading = false;
                photoInput.value = "";
            }
        });

        renderPhotos();
    }

    // --------------------------------------------------
    // CONDITIONAL LOCATION FIELDS
    // --------------------------------------------------

    /** @type {HTMLSelectElement | null} */
    const area = document.getElementById("Area");

    /** @type {HTMLElement | null} */
    const mainBuildingFields =
        document.getElementById("mainBuildingFields");

    /** @type {HTMLElement | null} */
    const libraryFields =
        document.getElementById("libraryFields");

    /** @type {HTMLElement | null} */
    const campusFields =
        document.getElementById("campusFields");

    if (area && mainBuildingFields && libraryFields && campusFields) {

        function updateLocationFields(clearSelections = false) {

            const groups = [
                mainBuildingFields,
                libraryFields,
                campusFields
            ];

            groups.forEach(function (group) {

                group.style.display = "none";

                group.querySelectorAll("select").forEach(
                    function (select) {

                        select.disabled = true;
                        select.required = false;

                        if (clearSelections) {
                            select.value = "";
                        }
                    }
                );
            });

            if (area.value === "Main Academic Building") {

                mainBuildingFields.style.display = "block";

                mainBuildingFields.querySelectorAll("select")
                    .forEach(function (select) {
                        select.disabled = false;
                        select.required = true;
                    });

            } else if (area.value === "Ninoy Aquino Library") {

                libraryFields.style.display = "block";

                /** @type {HTMLSelectElement | null} */
                const librarySelect =
                    document.getElementById("LibraryLocation");

                if (librarySelect) {
                    librarySelect.disabled = false;
                    librarySelect.required = true;
                }

            } else if (
                area.value === "Campus Grounds and Outdoor Areas"
            ) {

                campusFields.style.display = "block";

                /** @type {HTMLSelectElement | null} */
                const campusSelect =
                    document.getElementById("CampusArea");

                if (campusSelect) {
                    campusSelect.disabled = false;
                    campusSelect.required = true;
                }
            }
        }

        area.addEventListener("change", function () {
            updateLocationFields(true);
        });

        updateLocationFields(false);
    }

    // --------------------------------------------------
    // AUTOMATIC DRAFT SAVING
    // --------------------------------------------------

    /** @type {HTMLElement | null} */
    const draftStatus = document.getElementById("draftSaveStatus");

    if (draftStatus) {

        /** @type {ReturnType<typeof setTimeout> | null} */
        let saveTimer = null;

        let isSaving = false;
        let saveAgain = false;

        function getFieldValue(name) {

            /** @type {HTMLInputElement | HTMLSelectElement | HTMLTextAreaElement | null} */
            const field = form.querySelector(
                '[name="' + name + '"]'
            );

            return field ? field.value : "";
        }

        function getDraftData() {

            return {
                firstName: getFieldValue("FirstName"),
                lastName: getFieldValue("LastName"),
                categoryId: Number(getFieldValue("CategoryId")) || 0,
                description: getFieldValue("Description"),
                area: getFieldValue("Area"),
                floor: getFieldValue("Floor"),
                wing: getFieldValue("Wing"),
                libraryLocation: getFieldValue("LibraryLocation"),
                campusArea: getFieldValue("CampusArea"),
                landmark: getFieldValue("Landmark")
            };
        }

        function hasDraftData(data) {

            return Object.entries(data).some(function ([key, value]) {

                if (key === "categoryId") {
                    return Number(value) > 0;
                }

                return String(value ?? "").trim() !== "";
            });
        }

        async function saveDraft() {

            const data = getDraftData();

            if (!hasDraftData(data)) {
                draftStatus.textContent =
                    "Your progress is not saved yet.";
                return;
            }

            if (isSaving) {
                saveAgain = true;
                return;
            }

            isSaving = true;
            draftStatus.textContent = "Saving your draft...";

            try {
                const response = await fetch("/Reports/SaveDraft", {
                    method: "POST",
                    headers: {
                        "Content-Type": "application/json",
                        "RequestVerificationToken": token
                    },
                    body: JSON.stringify(data)
                });

                if (!response.ok) {
                    throw new Error(
                        "Draft could not be saved. HTTP " +
                        response.status
                    );
                }

                draftStatus.textContent =
                    "✓ Draft saved automatically.";

            } catch (error) {
                console.error("Draft saving error:", error);

                draftStatus.textContent =
                    "Unable to save. Please check your connection.";

            } finally {
                isSaving = false;

                if (saveAgain) {
                    saveAgain = false;
                    void saveDraft();
                }
            }
        }

        function scheduleSave() {

            if (saveTimer !== null) {
                clearTimeout(saveTimer);
            }

            draftStatus.textContent = "Changes detected...";

            saveTimer = setTimeout(function () {
                void saveDraft();
            }, 1000);
        }

        const fields = form.querySelectorAll(
            'input:not([type="hidden"]):not([type="file"]), select, textarea'
        );

        fields.forEach(function (element) {
            element.addEventListener("input", scheduleSave);
            element.addEventListener("change", scheduleSave);
        });

        if (hasDraftData(getDraftData())) {
            void saveDraft();
        }

        window.addEventListener("beforeunload", function () {

            if (saveTimer !== null) {
                clearTimeout(saveTimer);
            }
        });
    }

    // --------------------------------------------------
    // SAFE FORM SUBMISSION
    // --------------------------------------------------

    /** @type {HTMLButtonElement | null} */
    const submitButton =
        document.getElementById("submitReportButton");

    if (!submitButton) return;

    let isSubmitting = false;

    function resetSubmitButton() {

        if (isSubmitting) return;

        submitButton.disabled = false;
        submitButton.textContent = "Submit Report";
    }

    form.addEventListener("submit", function (event) {

        if (
            photoStatus &&
            photoStatus.textContent.trim().startsWith("Uploading")
        ) {
            event.preventDefault();

            alert(
                "Please wait until all photos finish uploading."
            );

            return;
        }

        if (
            photoInput &&
            photoInput.files &&
            photoInput.files.length > 0
        ) {
            event.preventDefault();

            alert(
                "Please wait until the selected photos finish uploading."
            );

            return;
        }

        if (isSubmitting) {
            event.preventDefault();
            return;
        }

        const isValid = form.checkValidity();

        if (!isValid) {
            event.preventDefault();
            form.reportValidity();
            return;
        }

        isSubmitting = true;

        submitButton.disabled = true;
        submitButton.textContent = "Submitting Report...";
    });

    form.addEventListener("input", resetSubmitButton);
    form.addEventListener("change", resetSubmitButton);

    window.addEventListener("pageshow", function () {

        isSubmitting = false;

        submitButton.disabled = false;
        submitButton.textContent = "Submit Report";
    });

});