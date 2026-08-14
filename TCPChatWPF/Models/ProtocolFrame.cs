using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace TCPChatWPF.Models
{
    public class ProtocolFrame
    {
        public const byte STX = 0x02;
        public const byte ETX = 0x03;

        public string Command { get; set; } = "    ";

        public byte[] MessageBytes { get; set; } = Array.Empty<byte>();

        public string Message
        {
            get => Encoding.UTF8.GetString(MessageBytes);
            set => MessageBytes = Encoding.UTF8.GetBytes(value ?? string.Empty);
        }

        public ProtocolFrame() { }

        public ProtocolFrame(string command, string message)
        {
            Command = NormalizeCommand(command);
            Message = message;
        }

        private static string NormalizeCommand(string cmd)
        {
            cmd ??= string.Empty;
            if (cmd.Length >= 4) return cmd.Substring(0, 4);
            return cmd.PadRight(4);
        }

        public byte[] Serialize()
        {
            byte[] cmdBytes = Encoding.ASCII.GetBytes(NormalizeCommand(Command));
            byte[] msgBytes = MessageBytes ?? Array.Empty<byte>();
            byte[] lengthBytes = ToBigEndian((uint)msgBytes.Length);

            ushort checksum = CalculateChecksum(cmdBytes, msgBytes);
            byte[] checksumBytes = ToBigEndian(checksum);

            using var ms = new MemoryStream();
            ms.WriteByte(STX);
            ms.Write(lengthBytes, 0, lengthBytes.Length);
            ms.Write(cmdBytes, 0, cmdBytes.Length);
            ms.Write(msgBytes, 0, msgBytes.Length);
            ms.Write(checksumBytes, 0, checksumBytes.Length);
            ms.WriteByte(ETX);

            return ms.ToArray();
        }

        public static ushort CalculateChecksum(byte[] cmdBytes, byte[] msgBytes)
        {
            uint sum = 0;
            foreach (byte b in cmdBytes) sum += b;
            foreach (byte b in msgBytes) sum += b;
            return (ushort)(sum % 65536);
        }

        public static byte[] ToBigEndian(uint value) => new byte[]
        {
            (byte)((value >> 24) & 0xFF),
            (byte)((value >> 16) & 0xFF),
            (byte)((value >> 8) & 0xFF),
            (byte)(value & 0xFF)
        };

        public static byte[] ToBigEndian(ushort value) => new byte[]
        {
            (byte)((value >> 8) & 0xFF),
            (byte)(value & 0xFF)
        };

        public static uint FromBigEndianUInt32(byte[] buf, int offset)
        {
            return (uint)((buf[offset] << 24) | (buf[offset + 1] << 16)
                         | (buf[offset + 2] << 8) | buf[offset + 3]);
        }

        public static ushort FromBigEndianUInt16(byte[] buf, int offset)
        {
            return (ushort)((buf[offset] << 8) | buf[offset + 1]);
        }
    }
}
