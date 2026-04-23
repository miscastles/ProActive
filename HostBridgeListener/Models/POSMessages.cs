using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace HostBridgeListener.Models
{
    public class POSMessages
    {
        public int Id { get; set; } // Primary key

        public string MessageDate { get; set; }       // Stores only the date
        public string MessageTime { get; set; }       // Stores only the time

        public string TerminalID { get; set; }          // Terminal ID
        public string ClientIP { get; set; }            // Client IP address
        public int ClientPort { get; set; }             // Client port
        
        public string MessageType { get; set; }         // Message type, e.g., 0211
        public int RawDataLength { get; set; }          // Length of message in bytes
        public string RawData { get; set; }             // Raw message bytes
        public int EncryptedBlockLength { get; set; }      // Encrypted portion of message
        public string EncryptedBlock { get; set; }      // Encrypted portion of message

        public string JsonData { get; set; }            // Parsed JSON string
        public string DataHash { get; set; }            // Data Hash string
        public string Mti { get; set; }                 // Message Type Indicator
        

        public string ReceivedAt { get; set; }        // Timestamp when message was received
        public string Notes { get; set; }               // Optional notes (errors, remarks)

        public string CorrelationID { get; set; }       // CorrelationID - Unique 
    }
}
