using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;

namespace TCPChatWPF.Models
{
    public class ClientSession
    {
        public int Id { get; set; }
        public TcpClient TcpClient { get; set; } = null!;
        public  NetworkStream Stream { get; set; } = null!;
        public string Endpoint { get; set; } = string.Empty;
        public List<byte> ReceiveBuffer { get; } = new List<byte>();

    }
}
