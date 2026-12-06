// CAMPUSCARE: SUBMIT A REPORT - EMAIL VERIFICATION
//
// Step 1: user types email -> "Send verification code" -> code section appears
// Step 2: user types 6-digit code -> "Start reporting" -> redirect to the reporting page

document.addEventListener("DOMContentLoaded", function () {

    const form = document.getElementById("verifyForm");

    // Only run on the verification page
    if (!form) {
        return;
    }

    const emailInput = document.getElementById("email");
    const codeInput = document.getElementById("code");
    const codeSection = document.getElementById("codeSection");
    const emailMessage = document.getElementById("emailMessage");
    const codeMessage = document.getElementById("codeMessage");
    const submitButton = document.getElementById("verifyButton");
    const resendButton = document.getElementById("resendButton");
    const changeEmailButton = document.getElementById("changeEmailButton");

    const emailPattern = /^[^\s@]+@[^\s@]+\.[^\s@]+$/;

    let codeSent = false;
    let busy = false;
    let cooldownTimer = null;


    // ---------- Events ----------

    form.addEventListener("submit", function (event) {
        event.preventDefault();

        if (busy) {
            return;
        }

        if (codeSent) {
            confirmCode();
        } else {
            sendCode();
        }
    });

    resendButton.addEventListener("click", function () {
        if (!busy) {
            sendCode();
        }
    });

    changeEmailButton.addEventListener("click", function () {
        codeSent = false;
        stopCooldown();

        emailInput.readOnly = false;
        codeSection.hidden = true;
        codeInput.value = "";

        showMessage(emailMessage, "");
        showMessage(codeMessage, "");
        updateButtonLabel();

        emailInput.focus();
    });

    // Digits only, max 6
    codeInput.addEventListener("input", function () {
        codeInput.value = codeInput.value.replace(/\D/g, "").slice(0, 6);
        showMessage(codeMessage, "");
        codeInput.classList.remove("is-invalid");
    });

    emailInput.addEventListener("input", function () {
        showMessage(emailMessage, "");
        emailInput.classList.remove("is-invalid");
    });


    // ---------- Step 1: send the code ----------

    async function sendCode() {
        const email = emailInput.value.trim();

        if (!emailPattern.test(email)) {
            showMessage(emailMessage, "Please enter a valid email address.", "error");
            emailInput.classList.add("is-invalid");
            emailInput.focus();
            return;
        }

        setBusy(true, codeSent ? null : "Sending...");

        try {
            const result = await post(form.dataset.sendUrl);

            if (!result.ok) {
                showMessage(emailMessage, result.data.message || "Something went wrong. Please try again.", "error");

                if (result.data.retryAfter) {
                    startCooldown(result.data.retryAfter);
                }
                return;
            }

            // Show the bottom part
            codeSent = true;
            emailInput.readOnly = true;
            codeSection.hidden = false;
            codeInput.value = "";

            showMessage(emailMessage, result.data.message, "success");
            showMessage(codeMessage, "");
            startCooldown(result.data.cooldown || 60);

            codeInput.focus();
        } catch {
            showMessage(emailMessage, "Network error. Please check your connection and try again.", "error");
        } finally {
            setBusy(false);
        }
    }


    // ---------- Step 2: check the code ----------

    async function confirmCode() {
        if (!/^\d{6}$/.test(codeInput.value)) {
            showMessage(codeMessage, "Enter the 6-digit code sent to your email.", "error");
            codeInput.classList.add("is-invalid");
            codeInput.focus();
            return;
        }

        setBusy(true, "Verifying...");

        try {
            const result = await post(form.dataset.confirmUrl);

            if (result.ok && result.data.redirectUrl) {
                // Go to the reporting page (keep the button disabled)
                window.location.href = result.data.redirectUrl;
                return;
            }

            showMessage(codeMessage, result.data.message || "Something went wrong. Please try again.", "error");
            codeInput.classList.add("is-invalid");

            // Code expired / too many tries: let them resend right away
            if (result.data.requestNew) {
                stopCooldown();
            }

            setBusy(false);
        } catch {
            showMessage(codeMessage, "Network error. Please check your connection and try again.", "error");
            setBusy(false);
        }
    }


    // ---------- Helpers ----------

    // Sends the form (email, code and anti-forgery token) to the server
    async function post(url) {
        const response = await fetch(url, {
            method: "POST",
            body: new FormData(form),
            headers: { "X-Requested-With": "XMLHttpRequest" }
        });

        let data = {};
        try {
            data = await response.json();
        } catch {
            // Response was not JSON
        }

        return { ok: response.ok, data: data };
    }

    function showMessage(element, text, type) {
        element.textContent = text || "";
        element.classList.remove("error", "success");

        if (type) {
            element.classList.add(type);
        }
    }

    function updateButtonLabel() {
        submitButton.textContent = codeSent ? "Start reporting" : "Send verification code";
    }

    function setBusy(isBusy, busyLabel) {
        busy = isBusy;
        submitButton.disabled = isBusy;

        if (isBusy && busyLabel) {
            submitButton.textContent = busyLabel;
        } else if (!isBusy) {
            updateButtonLabel();
        }
    }

    function startCooldown(seconds) {
        stopCooldown();

        let remaining = seconds;
        resendButton.disabled = true;
        resendButton.textContent = "Resend code (" + remaining + "s)";

        cooldownTimer = setInterval(function () {
            remaining--;

            if (remaining <= 0) {
                stopCooldown();
            } else {
                resendButton.textContent = "Resend code (" + remaining + "s)";
            }
        }, 1000);
    }

    function stopCooldown() {
        clearInterval(cooldownTimer);
        cooldownTimer = null;
        resendButton.disabled = false;
        resendButton.textContent = "Resend code";
    }

});
