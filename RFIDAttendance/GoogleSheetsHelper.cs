using Google.Apis.Auth.OAuth2;
using Google.Apis.Services;
using Google.Apis.Sheets.v4;
using Google.Apis.Sheets.v4.Data;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;

namespace RFIDAttendance
{
    public class GoogleSheetsHelper
    {
        private static readonly string ApplicationName = "RFID Automated Login System";
        private static readonly string SpreadsheetId = "YOUR_GOOGLE_SHEET_ID"; // ✅ Replace with actual Google Sheet ID
        private static readonly string CredentialsPath = Path.Combine(AppContext.BaseDirectory, "google-key.json"); // ✅ Ensure this file exists

        private SheetsService _service;

        public GoogleSheetsHelper()
        {
            InitializeService();
        }

        private void InitializeService()
        {
            try
            {
                using (var stream = new FileStream(CredentialsPath, FileMode.Open, FileAccess.Read))
                {
                    var credential = GoogleCredential.FromStream(stream)
                        .CreateScoped(SheetsService.Scope.Spreadsheets);

                    _service = new SheetsService(new BaseClientService.Initializer()
                    {
                        HttpClientInitializer = credential,
                        ApplicationName = ApplicationName,
                    });
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"❌ Google Sheets API Error: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        /// <summary>
        /// ✅ Logs a new attendance entry (Login Time recorded, Logout Time is empty initially)
        /// These methods throw if Google Sheets fails, so the screen only turns green after a real save.
        /// </summary>
        public async Task LogAttendanceAsync(string sheetName, string firstName, string lastName, string employeeID, string accessLevel, string loginTime)
        {
            var values = new List<IList<object>> { new List<object> { firstName, lastName, employeeID, accessLevel, loginTime, "", "" } };
            var request = new ValueRange { Values = values };

            string range = $"{sheetName}!A:G";
            var appendRequest = _service.Spreadsheets.Values.Append(request, SpreadsheetId, range);
            appendRequest.ValueInputOption = SpreadsheetsResource.ValuesResource.AppendRequest.ValueInputOptionEnum.RAW;

            await appendRequest.ExecuteAsync();
        }

        /// <summary>
        /// ✅ Ensures that the sheet exists, otherwise creates it and sets up headers.
        /// </summary>
        public async Task EnsureSheetExists(string sheetName)
        {
            var spreadsheet = await _service.Spreadsheets.Get(SpreadsheetId).ExecuteAsync();
            bool sheetExists = spreadsheet.Sheets.Any(sheet => sheet.Properties.Title == sheetName);

            if (!sheetExists)
            {
                var addSheetRequest = new AddSheetRequest { Properties = new SheetProperties { Title = sheetName } };
                var batchUpdateRequest = new BatchUpdateSpreadsheetRequest
                {
                    Requests = new List<Request> { new Request { AddSheet = addSheetRequest } }
                };

                await _service.Spreadsheets.BatchUpdate(batchUpdateRequest, SpreadsheetId).ExecuteAsync();

                // ✅ Add headers to new sheet
                string range = $"{sheetName}!A1:G1";
                var headerValues = new List<IList<object>> { new List<object> { "First Name", "Last Name", "Employee ID", "Access Level", "Login Time", "Logout Time", "Hours Logged" } };
                var headerRequest = new ValueRange { Values = headerValues };
                var updateRequest = _service.Spreadsheets.Values.Update(headerRequest, SpreadsheetId, range);
                updateRequest.ValueInputOption = SpreadsheetsResource.ValuesResource.UpdateRequest.ValueInputOptionEnum.USERENTERED;
                await updateRequest.ExecuteAsync();
            }
        }

        /// <summary>
        /// ✅ Fetches all data from a given sheet.
        /// </summary>
        public async Task<List<IList<object>>> GetSheetDataAsync(string sheetName)
        {
            var request = _service.Spreadsheets.Values.Get(SpreadsheetId, $"{sheetName}!A:G");
            var response = await request.ExecuteAsync();
            return response.Values?.ToList() ?? new List<IList<object>>();
        }

        /// <summary>
        /// ✅ Updates the logout time and hours logged for a user based on Employee ID.
        /// </summary>
        public async Task UpdateRowByEmployeeId(string sheetName, string employeeId, string logoutTime, string totalHours)
        {
            List<IList<object>> records = await GetSheetDataAsync(sheetName);
            int employeeColumnIndex = 2; // Column C (Employee ID)
            int logoutTimeColumnIndex = 5; // Column F (Logout Time)

            int foundRowIndex = -1;

            for (int i = records.Count - 1; i >= 1; i--) // Start from last row
            {
                var row = records[i];

                if (row.Count > employeeColumnIndex && row[employeeColumnIndex].ToString().Trim() == employeeId.Trim()
                    && (row.Count <= logoutTimeColumnIndex || string.IsNullOrWhiteSpace(row[logoutTimeColumnIndex]?.ToString())))
                {
                    foundRowIndex = i + 1; // Convert to 1-based index
                    break;
                }
            }

            if (foundRowIndex == -1)
            {
                throw new InvalidOperationException($"No open session found for ID {employeeId}");
            }

            var values = new List<IList<object>> { new List<object> { logoutTime, totalHours } };
            var request = new ValueRange { Values = values };

            string range = $"{sheetName}!F{foundRowIndex}:G{foundRowIndex}"; // ✅ Update Columns F and G

            var updateRequest = _service.Spreadsheets.Values.Update(request, SpreadsheetId, range);
            updateRequest.ValueInputOption = SpreadsheetsResource.ValuesResource.UpdateRequest.ValueInputOptionEnum.RAW;
            await updateRequest.ExecuteAsync();
        }

        /// <summary>
        /// ✅ Fetches all sheet names in the spreadsheet.
        /// </summary>
        public async Task<List<string>> GetAllSheetNamesAsync()
        {
            try
            {
                var request = _service.Spreadsheets.Get(SpreadsheetId);
                var response = await request.ExecuteAsync();

                return response.Sheets.Select(sheet => sheet.Properties.Title).ToList();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ Error fetching sheet names: {ex.Message}");
                return new List<string>();
            }
        }

        /// <summary>
        /// ✅ Creates a new sheet if it does not exist.
        /// </summary>
        public async Task CreateSheetAsync(string sheetName)
        {
            try
            {
                var addSheetRequest = new AddSheetRequest { Properties = new SheetProperties { Title = sheetName } };
                var batchUpdateRequest = new BatchUpdateSpreadsheetRequest
                {
                    Requests = new List<Request> { new Request { AddSheet = addSheetRequest } }
                };

                var request = _service.Spreadsheets.BatchUpdate(batchUpdateRequest, SpreadsheetId);
                await request.ExecuteAsync();
                Console.WriteLine($"✅ Created new sheet: {sheetName}");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ Error creating sheet: {ex.Message}");
            }
        }
    }
}
