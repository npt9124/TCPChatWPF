using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace TCPChatWPF.Models
{
    public class CommandType
    {
        public const string Join = "JOIN";
        public const string RequestSend = "REQT";
        public const string ResponseYes = "RSPY";
        public const string ResponseNo = "RSPN";
        public const string ChatMessage = "MESSAGE";
        public const string Ack = "ACK";
        public const string Nack = "NACK";
        public const string Error = "Error";
    }
}
