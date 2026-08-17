using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using TCPChatWPF.Models;

namespace TCPChatWPF.Services
{
    public class TcpServerService
    {
        private const int MaxClients = 2;

        private TcpListener? _listener;
        private readonly List<ClientSession> _clients = new();
        private CancellationTokenSource? _cts;
        private int _nextClientId = 1;

        public bool IsRunning { get; private set; }

        public event Action<string>? OnLog;
        public event Action<int, string>? OnClientConnected;      
        public event Action<int>? OnClientDisconnected;          
        public event Action<int, string, string>? OnFrameReceived;

        private async Task RejectClientAsync(TcpClient tcpClient)
        {
            Log(
                "Đã đủ 2 Client, " +
                "từ chối kết nối mới.");


            try
            {
                ProtocolFrame errorFrame =  new ProtocolFrame( CommandType.Error,  "Server full (2/2)");
                byte[] data = errorFrame.Serialize();
                NetworkStream stream = tcpClient.GetStream();
                await stream.WriteAsync(data,0,data.Length);
            }
            catch { }
            finally
            {
                tcpClient.Close();
            }
        }

        private ClientSession CreateClientSession(TcpClient tcpClient)
        {
            return new ClientSession
            {
                Id = _nextClientId++,

                TcpClient = tcpClient,

                Stream = tcpClient.GetStream(),

                Endpoint = tcpClient.Client.RemoteEndPoint?.ToString()?? "unknown"
            };
        }

        private async Task AcceptClientsAsync(CancellationToken token)
        {
            try
            {
                while (!token.IsCancellationRequested)
                {
                    TcpClient tcpClient = await _listener!.AcceptTcpClientAsync();
                    if (_clients.Count >= MaxClients)
                    {
                        await RejectClientAsync(tcpClient);
                        continue;
                    }
                    ClientSession client =CreateClientSession(tcpClient);
                    _clients.Add(client);

                    Log(
                        $"Client #{client.Id} " +
                        $"kết nối từ {client.Endpoint}");
                    OnClientConnected?.Invoke(client.Id,client.Endpoint);
                    _ = HandleClientAsync(client,token);
                }
            }
            catch (ObjectDisposedException)
            {
            }
            catch (Exception ex)
            {
                if (!token.IsCancellationRequested)
                {
                    Log(
                        $"Lỗi Accept: {ex.Message}");
                }
            }
        }

        public void Start(string ipAddress, int port)
        {
            if (IsRunning) return;

            IPAddress ip = IPAddress.Parse(ipAddress);
            _listener = new TcpListener(ip, port);
            _listener.Start();
            IsRunning = true;
            _cts = new CancellationTokenSource();

            Log($"Server đã khởi động tại {ipAddress}:{port}, đang chờ client kết nối...");

            _ = AcceptClientsAsync(_cts.Token);
        }

        public void Stop()
        {
            if (!IsRunning) return;
            _cts?.Cancel();
            foreach (var c in _clients.ToList())CloseClient(c);
            _listener?.Stop();
            IsRunning = false;
            Log("Server đã dừng.");
        }

        private async Task HandleClientAsync(ClientSession client, CancellationToken token)
        {
            var readBuf = new byte[4096];
            try
            {
                while (!token.IsCancellationRequested && client.TcpClient.Connected)
                {
                    int bytesRead = await client.Stream.ReadAsync(readBuf, 0, readBuf.Length, token);
                    if (bytesRead == 0) break;
                    client.ReceiveBuffer.AddRange(readBuf.Take(bytesRead));
                    while (TryExtractFrame(client.ReceiveBuffer, out var frame, out var consumed, out var checksumOk))
                    {
                        client.ReceiveBuffer.RemoveRange(0, consumed);

                        if (!checksumOk)
                        {
                            Log($"[Client #{client.Id}] Checksum hoặc ETX không hợp lệ -> Gửi NACK");
                            await SendFrameAsync(client, new ProtocolFrame(CommandType.Nack, "Invalid checksum/ETX"));
                            continue;
                        }
                        Log($"[Client #{client.Id}] Nhận frame: CMD={frame.Command.Trim()} MSG=\"{frame.Message}\"");
                        OnFrameReceived?.Invoke(client.Id, frame.Command.Trim(), frame.Message);

                        await SendFrameAsync(client, new ProtocolFrame(CommandType.Ack, ""));
                        await RelayToOtherClientAsync(client.Id, frame);
                    }
                }
            }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                Log($"[Client #{client.Id}] Lỗi: {ex.Message}");
            }
            finally
            {
                CloseClient(client);
            }
        }

        private bool TryExtractFrame(List<byte> buffer, out ProtocolFrame frame, out int consumed, out bool checksumOk)
        {
            frame = null!;
            consumed = 0;
            checksumOk = false;

            int stxIndex = buffer.IndexOf(ProtocolFrame.STX);
            if (stxIndex < 0)
            {
                buffer.Clear();
                return false;
            }
            if (stxIndex > 0)
            {
                buffer.RemoveRange(0, stxIndex);
            }

            const int headerSize = 9;
            if (buffer.Count < headerSize) return false;

            ReadOnlySpan<byte> bufSpan = buffer.ToArray();

            uint msgLen = ProtocolFrame.FromBigEndianUInt32(bufSpan.Slice(1, 4).ToArray(), 0);
            string command = Encoding.ASCII.GetString(bufSpan.Slice(5, 4));

            int totalFrameLen = headerSize + (int)msgLen + 2 + 1;
            if (buffer.Count < totalFrameLen) return false; 

            byte[] msgBytes = bufSpan.Slice(headerSize, (int)msgLen).ToArray();
            ushort recvChecksum = ProtocolFrame.FromBigEndianUInt16(bufSpan.Slice(totalFrameLen - 3, 2).ToArray(), 0);
            byte etx = bufSpan[totalFrameLen - 1];

            byte[] cmdBytes = Encoding.ASCII.GetBytes(command);
            ushort calcChecksum = ProtocolFrame.CalculateChecksum(cmdBytes, msgBytes);

            checksumOk = (etx == ProtocolFrame.ETX) && (recvChecksum == calcChecksum);
            frame = new ProtocolFrame(command, Encoding.UTF8.GetString(msgBytes));
            consumed = totalFrameLen;

            return true;
        }

        private async Task RelayToOtherClientAsync(int senderId, ProtocolFrame frame)
        {
            ClientSession? receiver = _clients.FirstOrDefault(client => client.Id != senderId);
            if (receiver == null)
            {
                Log("Chưa có client thứ 2 để chuyển tiếp tin nhắn.");
                return;
            }
            await SendFrameAsync(receiver, frame);
        }
        public async Task SendFrameAsync(ClientSession client, ProtocolFrame frame)
        {
            try
            {
                byte[] data = frame.Serialize();
                await client.Stream.WriteAsync(data, 0, data.Length);
            }
            catch (Exception ex)
            {
                Log($"Gửi tới Client #{client.Id} lỗi: {ex.Message}");
            }
        }

        private void CloseClient(ClientSession session)
        {
            try
            {
                session.Stream?.Close();
                session.TcpClient?.Close();
            }
            catch { }

            if (_clients.Remove(session))
            {
                Log($"Client #{session.Id} đã ngắt kết nối.");
                OnClientDisconnected?.Invoke(session.Id);
            }
        }

        private void Log(string msg) => OnLog?.Invoke(msg);
    }
}
