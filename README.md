# Robostangs RFID Sign-In System

A Windows app that signs people in and out of FIRST Robotics Team 548 (Robostangs) meetings and events with RFID badges.

Hold a badge up to the reader and your name appears on the screen while the time is saved to a Google Sheet. Tap again to sign out, and the app adds up your hours.

## How it works

1. Each badge stores a first name, last name, ID number, and role letter.
2. The app reads the badge through a Balluff RFID reader over a serial connection.
3. It looks up the ID in the sheet for the selected event. An open sign-in from the last 12 hours means the tap is a sign-out. Otherwise, it starts a new row.
4. The screen turns green once the row is saved, or red if it wasn't.
5. Each event type gets its own tab, created the first time it's used.

## Built with

- C#, .NET 8, and WPF
- Balluff BIS M-410 RFID reader and badges
- Google Sheets API
- Material Design in XAML Toolkit

## Setup

1. Create a Google service account key and share your Google Sheet with that account.
2. In `GoogleSheetsHelper.cs`, replace `YOUR_GOOGLE_SHEET_ID` with your sheet's ID.
3. Build the project, then put the key next to the built app as `google-key.json`. Never commit the key.
4. Run the app, pick the reader's COM port and an event, and click Start.

## Credits

- **Sohum Shah:** project lead; most of the design, coding, and testing
- **Anjesh Shekhar (Balluff):** software mentor
- **John Takacs (Balluff):** provided the hardware
- **Kurt Murray:** team mentor who assigned the project
