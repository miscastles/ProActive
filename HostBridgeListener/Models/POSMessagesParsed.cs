using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace HostBridgeListener.Models
{
    public class POSMessagesParsed
    {
        public int MessageID { get; set; }            // Primary key / reference to raw message
        public string MessageDate { get; set; }       // Stores only the date
        public string MessageTime { get; set; }       // Stores only the time
        public int JsonDataLength { get; set; }       // Length of JSON string
        public string JsonData { get; set; }          // JSON representation of parsed message
        public string JsonDataHash { get; set; }          // JSON hash
        public string TerminalID { get; set; }        // Terminal ID
        public string ClientIP { get; set; }            // Client IP address
        public int ClientPort { get; set; }             // Client port
        public int MessageTypeID { get; set; }          // MessageTypeID
        public string MessageType { get; set; }         // Message type, e.g., 0211
        public string ProcessedAt { get; set; }     // When the message was processed
        public string Notes { get; set; }             // Optional notes
        public string MerchantName { get; set; }       // Stores only the MerchantName
        public string TID { get; set; }       // Stores only the TID
        public string MID { get; set; }       // Stores only the MID
        public string ErrorMessage { get; set; }       // Stores only the ErrorMessage
        public string ErrorCode { get; set; }       // Stores only the ErrorCode
        public string RawDataHash { get; set; }     // Store raw data hash
    }
}
