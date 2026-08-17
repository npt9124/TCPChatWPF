using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using TCPChatWPF.Services;

namespace TCPChatWPF.ViewModels
{
    public class ServerViewModel : INotifyPropertyChanged
    {
        private readonly TcpServerService _server = new();

        private string _ipAddress = "192.168.123.1";
        public string IpAddress
        {
            get => _ipAddress;
            set { _ipAddress = value; OnPropertyChanged(); }
        }

        private int _port = 8888;
        public int Port
        {
            get => _port;
            set { _port = value; OnPropertyChanged(); }
        }

        private string _statusText = "Chưa khởi động";
        public string StatusText
        {
            get => _statusText;
            set { _statusText = value; OnPropertyChanged(); }
        }

        public ObservableCollection<string> LogItems { get; } = new();

        public RelayCommand StartCommand { get; }
        public RelayCommand StopCommand { get; }

        public ServerViewModel()
        {
            StartCommand = new RelayCommand(StartServer, () => !_server.IsRunning);
            StopCommand = new RelayCommand(StopServer, () => _server.IsRunning);

            _server.OnLog += AddLog;
            _server.OnClientConnected += (id, ep) => AddLog($"[+] Client #{id} kết nối ({ep})");
            _server.OnClientDisconnected += id => AddLog($"[-] Client #{id} ngắt kết nối");
            _server.OnFrameReceived += (id, cmd, msg) => AddLog($"Client #{id} => {cmd}: {msg}");
        }

        private void StartServer()
        {
            try
            {
                _server.Start(IpAddress, Port);
                StatusText = $"Đang chạy tại {IpAddress}:{Port}";
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Không thể khởi động server: {ex.Message}", "Lỗi",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void StopServer()
        {
            _server.Stop();
            StatusText = "Đã dừng";
        }

        private void AddLog(string msg)
        {
            Application.Current.Dispatcher.Invoke(() =>
            {
                LogItems.Add($"{DateTime.Now:HH:mm:ss} - {msg}");
            });
        }

        public event PropertyChangedEventHandler? PropertyChanged;
        private void OnPropertyChanged([CallerMemberName] string? name = null)
            => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}
