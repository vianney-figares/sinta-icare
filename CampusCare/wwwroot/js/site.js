
// CAMPUSCARE BACKGROUND SLIDESHOW

document.addEventListener("DOMContentLoaded", function () {

    const slides = document.querySelectorAll(".hero-slide");

    // Stop if there are no slideshow images
    if (slides.length === 0) {
        return;
    }

    let currentSlide = 0;

    // Change background every 5 seconds
    setInterval(function () {

        // Hide current image
        slides[currentSlide].classList.remove("active");

        // Move to the next image
        currentSlide = (currentSlide + 1) % slides.length;

        // Show next image
        slides[currentSlide].classList.add("active");

    }, 5000);

});
