# Sinta iCare landing page update

This is the updated ASP.NET Core MVC project.

## Changes included
- Updated the landing page title to **Sinta iCare**.
- Updated the tagline to **Your Campus, Your Voice, Our Care**.
- Added **Submit a Report** and **Track Concern** to the landing-page navigation.
- Connected Submit a Report to the existing `Reports/Verify` page.
- Connected Track Concern in the navigation and on the verification page to the same placeholder page at `/Home/TrackConcern`.
- Added the **Admin Login** button at the right side of the navigation bar.
- Changed the landing/about contact email to `sintaicare.contact@gmail.com`.
- Kept the existing hero slideshow, campus images, logo, and other page content.

## Open and run in Visual Studio
1. Extract this ZIP file to a folder on your computer.
2. Open `CampusCare.slnx` in Visual Studio.
3. Wait for NuGet packages to restore.
4. In Solution Explorer, right-click the `CampusCare` project and choose **Set as Startup Project** if it is not already selected.
5. Press **F5** or click **https** to run the application.
6. On the home page, test the navbar links, the two hero buttons, and Admin Login.
7. Open Submit a Report and scroll down to test the Track Concern button.

## Track Concern placeholder
Both Track Concern links currently open `/Home/TrackConcern`. This is a simple placeholder page so that the destination is ready for the tracking feature later.

## Notes
- The .NET SDK was not available in the environment used to prepare this update, so a local `dotnet build` could not be run here. Please run the project in Visual Studio and report any build errors if they appear.
\n\n## Latest navigation improvements\n- Reduced the desktop navigation bar height.\n- Kept the shared navigation links visible on the Submit a Report page.\n- Restored the red active-page pill and light-red hover/focus pill.\n