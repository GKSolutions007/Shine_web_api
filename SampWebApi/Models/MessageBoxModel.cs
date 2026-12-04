using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;

namespace SampWebApi.Models
{
    // Body of POST api/messagebox/send
    public class MessageSendModel
    {
        public string CompanyCode { get; set; }
        public int UserID { get; set; }
        public int ConversationID { get; set; }
        public string MessageText { get; set; }
        public string MessageType { get; set; }      // TEXT, IMAGE or FILE
        public string FileName { get; set; }
        public string ContentType { get; set; }
        public string FileBase64 { get; set; }       // null or empty for text messages
        public long? ReplyToMessageID { get; set; }  // message being replied to, optional
    }

    // Body of POST api/messagebox/forward
    public class MessageForwardModel
    {
        public string CompanyCode { get; set; }
        public int UserID { get; set; }
        public int AttachmentID { get; set; }
        public string ToUserIDs { get; set; }        // comma separated user IDs
    }

    // Body of POST api/messagebox/creategroup
    public class MessageGroupModel
    {
        public string CompanyCode { get; set; }
        public int UserID { get; set; }
        public string Title { get; set; }
        public string MemberIDs { get; set; }        // comma separated user IDs
    }
}