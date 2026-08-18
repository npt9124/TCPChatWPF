using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Buffers.Binary;

namespace TCPChatWPF.Models
{
    public class ProtocolFrame
    {
        public const byte STX = 0x02;
        public const byte ETX = 0x03;
        private const int LengthSize = 4;
        private const int CommandSize = 4;
        private const int ChecksumSize = 2;

        public string Command { get; set; } = "    ";

        public byte[] MessageBytes { get; set; } = Array.Empty<byte>();

        public string Message
        {
            get => Encoding.UTF8.GetString(MessageBytes);
            set => MessageBytes = Encoding.UTF8.GetBytes(value ?? string.Empty);
        }

        public ProtocolFrame(string command, string message)
        {
            Command = NormalizeCommand(command);
            Message = message;
        }
       
        private static string NormalizeCommand(string cmd)
        {
            cmd ??= string.Empty;
            if (cmd.Length > CommandSize) return cmd.Substring(0, CommandSize);
            return cmd.PadRight(CommandSize);
        }

        public static byte[] ToBigEndian(uint value)
        {
            var buf = new byte[4];
            BinaryPrimitives.WriteUInt32BigEndian(buf, value);
            return buf;
        }

        public static byte[] ToBigEndian(ushort value)
        {
            var buf = new byte[2];
            BinaryPrimitives.WriteUInt16BigEndian(buf, value);
            return buf;
        }
        public static ushort CalculateChecksum(byte[] cmdBytes, byte[] msgBytes)
        {
            uint sum = 0;
            foreach (byte b in cmdBytes) sum += b;
            foreach (byte b in msgBytes) sum += b;
            return (ushort)(sum % 65536);
        }
        // ProtocolFrame => một mảng byte để gửi qua Socket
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
        public static uint FromBigEndianUInt32(byte[] buf, int offset)
        {
            return BinaryPrimitives.ReadUInt32BigEndian(buf.AsSpan(offset, 4));
        }

        public static ushort FromBigEndianUInt16(byte[] buf, int offset)
        {
            return BinaryPrimitives.ReadUInt16BigEndian(buf.AsSpan(offset, 2));
        }
    }
}
