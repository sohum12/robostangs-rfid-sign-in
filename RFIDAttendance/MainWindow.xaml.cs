#pragma warning disable CS8618 // Suppress non-nullable warnings

using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO.Ports;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Collections.Generic;
using System.Globalization;
using System.Windows.Data;
using Google.Apis.Auth.OAuth2;
using Google.Apis.Services;
using Google.Apis.Sheets.v4;
using Google.Apis.Sheets.v4.Data;
using System.IO;
using System.Windows.Media;
using System.Reflection;

namespace RFIDAttendance
{
    public partial class MainWindow : Window, INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler? PropertyChanged;
        protected virtual void OnPropertyChanged(string propertyName)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }

        public ObservableCollection<string> AvailablePorts { get; set; } = new ObservableCollection<string>();
        public ObservableCollection<string> DebugLogs { get; set; } = new ObservableCollection<string>();
        public ObservableCollection<string> Locations { get; set; } = new ObservableCollection<string>
        {
            "FRC- Robostangs",
            "FLL",
            "K-3 Girl Scouts",
            "All team meeting",
            "FLL Explore meeting",
            "FLL Challenge Competition",
            "Unified Robotics Competition",
            "Robostangs Riptide",
            "Kickoff",
            "Competition Showcase",
            "Milford District Competition",
            "Jackson at Columbia District Competition",
            "FIRST in Michigan State Championship",
            "FIRST Championship in Houston",
            "Parent Mentors"
        };

        private SerialPort? serialPort;
        private CancellationTokenSource? cancellationTokenSource;
        private readonly BadgeTracker badgeTracker = new BadgeTracker();

        private string _selectedPort = "";
        public string SelectedPort
        {
            get => _selectedPort;
            set
            {
                _selectedPort = value;
                OnPropertyChanged(nameof(SelectedPort));
            }
        }

        private string _selectedLocation = "FRC- Robostangs";
        public string SelectedLocation
        {
            get => _selectedLocation;
            set
            {
                _selectedLocation = value;
                OnPropertyChanged(nameof(SelectedLocation));
            }
        }

        private bool _isScanning = false;
        public bool IsScanning
        {
            get => _isScanning;
            set
            {
                _isScanning = value;
                OnPropertyChanged(nameof(IsScanning));
            }
        }

        private string _firstName = "N/A";
        public string FirstName
        {
            get => _firstName;
            set
            {
                _firstName = value;
                OnPropertyChanged(nameof(FirstName));
            }
        }

        private string _lastName = "N/A";
        public string LastName
        {
            get => _lastName;
            set
            {
                _lastName = value;
                OnPropertyChanged(nameof(LastName));
            }
        }

        private string _employeeID = "0000";
        public string EmployeeID
        {
            get => _employeeID;
            set
            {
                _employeeID = value;
                OnPropertyChanged(nameof(EmployeeID));
            }
        }

        private string _accessLevel = "?";
        public string AccessLevel
        {
            get => _accessLevel;
            set
            {
                _accessLevel = value.Length > 0 ? value[0].ToString() : "?";
                OnPropertyChanged(nameof(AccessLevel));
            }
        }

        private GoogleSheetsHelper googleSheetsHelper = new GoogleSheetsHelper();

        public ICommand StartCommand { get; }
        public ICommand StopCommand { get; }
        public ICommand RefreshCommand { get; }

        public MainWindow()
        {
            InitializeComponent();
            DataContext = this;

            RefreshPorts();
            SelectedPort = AvailablePorts.Count > 0 ? AvailablePorts[0] : "";

            StartCommand = new RelayCommand(_ => StartRFID());
            StopCommand = new RelayCommand(_ => StopRFID());
            RefreshCommand = new RelayCommand(_ => RefreshPorts());
        }

        private void StartRFID()
        {
            if (string.IsNullOrEmpty(SelectedPort))
            {
                LogDebug("⚠ Please select a COM port before starting.");
                return;
            }

            StopRFID(); // Ensure any previous scanning session is stopped

            try
            {
                serialPort = new SerialPort(SelectedPort, 9600, Parity.None, 8, StopBits.One);
                serialPort.Open();
                serialPort.DiscardInBuffer();

                badgeTracker.Reset();
                cancellationTokenSource = new CancellationTokenSource();
                IsScanning = true;  // 🔹 Disable Start, Refresh, and ComboBoxes

                LogDebug($"📡 RFID Scanner Started on {SelectedPort} at {SelectedLocation}");

                Task.Run(() => ContinuousTagSearch(cancellationTokenSource.Token), cancellationTokenSource.Token);
            }
            catch (Exception ex)
            {
                LogDebug($"❌ Error opening port: {ex.Message}");
                IsScanning = false;  // 🔹 Re-enable UI if Start fails
            }
        }


        private void StopRFID()
        {
            if (cancellationTokenSource != null)
            {
                cancellationTokenSource.Cancel();
                cancellationTokenSource.Dispose();
                cancellationTokenSource = null;
            }

            if (serialPort != null && serialPort.IsOpen)
            {
                try
                {
                    serialPort.Close();
                    LogDebug("🛑 RFID Scanner Stopped.");
                }
                catch (Exception ex)
                {
                    LogDebug($"❌ Error closing port: {ex.Message}");
                }
            }

            IsScanning = false; // 🔹 Re-enable Start, Refresh, and ComboBoxes when stopping
        }


        private void RefreshPorts()
        {
            AvailablePorts.Clear();
            foreach (var port in SerialPort.GetPortNames())
            {
                AvailablePorts.Add(port);
            }
            SelectedPort = AvailablePorts.Count > 0 ? AvailablePorts[0] : "";
            LogDebug("🔄 COM Ports Refreshed.");
        }

        private bool IsTagPresent()
        {
            if (serialPort == null || !serialPort.IsOpen) return false;

            byte[] command = { 0x02, 0x02, 0x00, 0x03, 0x08, 0x07, 0xD0, 0x03 };
            serialPort.Write(command, 0, command.Length);
            Thread.Sleep(100);

            return serialPort.BytesToRead > 0;
        }

        private string ReadTagData()
        {
            if (serialPort == null || !serialPort.IsOpen) return string.Empty;

            serialPort.DiscardInBuffer();

            byte[] command = { 0x02, 0x02, 0x00, 0x07, 0x05, 0x00, 0x00, 0x00, 0x64, 0x07, 0xD0, 0x03 };
            serialPort.Write(command, 0, command.Length);
            Thread.Sleep(1000); // Give the reader time to read the badge and send all 106 bytes

            if (serialPort.BytesToRead >= 106)
            {
                byte[] buffer = new byte[106];
                int bytesRead = serialPort.Read(buffer, 0, buffer.Length);

                if (bytesRead >= 6 && buffer[0] == 0x02 && buffer[1] == 0x02)
                {
                    byte[] trimmedData = new byte[100];
                    Array.Copy(buffer, 5, trimmedData, 0, 100);
                    return Encoding.ASCII.GetString(trimmedData).Trim();
                }
            }

            return string.Empty;
        }

        private async Task ProcessTagData(string tagData)
        {
            tagData = tagData.Trim();

            if (string.IsNullOrEmpty(tagData))
            {
                LogDebug("⚠ Empty tag data received.");
                Application.Current.Dispatcher.Invoke(() =>
                {
                    IDCardBorder.Background = new SolidColorBrush(Colors.Red); // ❌ Error: Red background
                });
                await Task.Delay(2000); // Show error for 2 seconds
                Application.Current.Dispatcher.Invoke(() =>
                {
                    IDCardBorder.Background = new SolidColorBrush(Colors.White);
                });
                return;
            }

            // BadgeParser accepts names with spaces, hyphens, and apostrophes
            if (!BadgeParser.TryParse(tagData, out string firstName, out string lastName, out string employeeId, out string accessLevel))
            {
                LogDebug($"⚠ Invalid tag detected. Skipping login: {tagData}");

                // ❌ Turn ID background red for 2 seconds to indicate error
                Application.Current.Dispatcher.Invoke(() =>
                {
                    IDCardBorder.Background = new SolidColorBrush(Colors.Red);
                });

                await Task.Delay(2000);

                Application.Current.Dispatcher.Invoke(() =>
                {
                    IDCardBorder.Background = new SolidColorBrush(Colors.White);
                });

                return; // ❌ Do not proceed with logging the user in
            }

            FirstName = firstName;
            LastName = lastName;
            EmployeeID = employeeId;
            AccessLevel = accessLevel;

            // ✅ Valid tag detected, process it
            LogDebug($"✅ Processed Tag: [ID: {EmployeeID}] {FirstName} {LastName} - Access: {AccessLevel}");

            // ✅ Check Google Sheets if user is already logged in
            bool saved = await CheckAndLogAttendance();

            // Green only once Google Sheets has saved the row. Red means it wasn't saved.
            Application.Current.Dispatcher.Invoke(() =>
            {
                IDCardBorder.Background = new SolidColorBrush(saved ? Colors.Green : Colors.Red);
            });

            if (!saved)
            {
                LogDebug("❌ Not saved. Take the badge off the reader and tap again.");
            }

            await Task.Delay(3000);

            Application.Current.Dispatcher.Invoke(() =>
            {
                IDCardBorder.Background = new SolidColorBrush(Colors.White);
            });

            //await Task.Delay(3000);
            // ✅ Blank out fields after logging the data
            Application.Current.Dispatcher.Invoke(() =>
            {
                FirstName = "N/A";
                LastName = "N/A";
                EmployeeID = "0000";
                AccessLevel = "?";
            });

            LogDebug("🔄 Ready for next scan...");
        }

        private void LogDebug(string message)
        {
            Application.Current.Dispatcher.Invoke(() =>
            {
                DebugLogs.Insert(0, $"{DateTime.Now:HH:mm:ss} - {message}");
            });
        }


        private async Task ContinuousTagSearch(CancellationToken cancellationToken)
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                string tagData = IsTagPresent() ? ReadTagData() : string.Empty;

                // A badge left on the reader only counts once
                if (badgeTracker.IsNewTap(tagData))
                {
                    await ProcessTagData(tagData);
                }

                await Task.Delay(3000, cancellationToken);
            }
        }

        // Returns true only if Google Sheets saved the sign-in or sign-out
        private async Task<bool> CheckAndLogAttendance()
        {
            string formattedSheetName = SelectedLocation.Replace(" ", "_");

            LogDebug($"📊 Checking Google Sheets for active session in '{formattedSheetName}'...");

            List<IList<object>> records;
            try
            {
                await googleSheetsHelper.EnsureSheetExists(formattedSheetName);
                records = await googleSheetsHelper.GetSheetDataAsync(formattedSheetName);
            }
            catch (Exception ex)
            {
                // Without the sheet we can't tell a sign-in from a sign-out, so record nothing
                LogDebug($"❌ Couldn't read Google Sheets: {ex.Message}");
                return false;
            }

            int employeeColumnIndex = 2;  // ✅ Employee ID is in Column C (Index 2)
            int loginTimeColumnIndex = 4; // ✅ Login Time is in Column E (Index 4)
            int logoutTimeColumnIndex = 5; // ✅ Logout Time is in Column F (Index 5)

            int foundRowIndex = -1;
            DateTime lastLoginTime = DateTime.MinValue;

            DateTime currentTime = DateTime.Now;
            TimeSpan twelveHours = TimeSpan.FromHours(12);

            for (int i = records.Count - 1; i >= 1; i--) // Start from last row (skip header)
            {
                var row = records[i];

                if (row.Count > employeeColumnIndex && row[employeeColumnIndex].ToString().Trim() == EmployeeID.Trim())
                {
                    if (row.Count > loginTimeColumnIndex && DateTime.TryParse(row[loginTimeColumnIndex].ToString().Trim(), out lastLoginTime))
                    {
                        bool isWithin12Hours = (currentTime - lastLoginTime) <= twelveHours;

                        if (row.Count <= logoutTimeColumnIndex || string.IsNullOrWhiteSpace(row[logoutTimeColumnIndex]?.ToString()))
                        {
                            if (isWithin12Hours)
                            {
                                foundRowIndex = i + 1; // ✅ Convert to 1-based index for Google Sheets
                                break;
                            }
                        }
                    }
                }
            }

            if (foundRowIndex != -1)
            {
                try
                {
                    string logoutTime = currentTime.ToString("yyyy-MM-dd HH:mm:ss");

                    // ✅ Parse login time from Google Sheets row
                    string loginTimeStr = records[foundRowIndex - 1][loginTimeColumnIndex].ToString().Trim();
                    DateTime loginTime = DateTime.ParseExact(loginTimeStr, "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);

                    // ✅ Calculate hours logged
                    TimeSpan loggedHours = currentTime - loginTime;
                    string totalHours = $"{loggedHours.TotalHours:F2}"; // Format to 2 decimal places

                    // ✅ Update Google Sheets using column-based approach
                    await googleSheetsHelper.UpdateRowByEmployeeId(formattedSheetName, EmployeeID, logoutTime, totalHours);

                    LogDebug($"✅ Logout recorded at {logoutTime}. Total Hours: {totalHours} hrs");
                    return true;
                }
                catch (Exception ex)
                {
                    LogDebug($"❌ Error recording logout: {ex.Message}");
                    return false;
                }
            }
            else
            {
                LogDebug("🔄 No active session within the last 12 hours. Logging new entry.");
                try
                {
                    await googleSheetsHelper.LogAttendanceAsync(formattedSheetName, FirstName, LastName, EmployeeID, AccessLevel, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
                    return true;
                }
                catch (Exception ex)
                {
                    LogDebug($"❌ Error recording login: {ex.Message}");
                    return false;
                }
            }
        }

    }
}
