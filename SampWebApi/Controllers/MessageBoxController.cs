using Newtonsoft.Json;
using SampWebApi.BuisnessLayer;
using SampWebApi.Models;
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Web.Http;
using System.Web.Http.Cors;

namespace SampWebApi.Controllers
{
    /// <summary>
    /// Message Box (chat) endpoints. Every action calls one uspMsg* procedure from
    /// "api\SQL Scripts\MessageBox_Tables_and_SPs.sql" and returns the DataTable serialized as a JSON string,
    /// the same format the UI's ApiCallController.Executeapidatatable expects.
    /// </summary>
    [EnableCors(origins: "*", headers: "*", methods: "*")]
    public class MessageBoxController : ApiController
    {
        clsBusinessLayer bl = new clsBusinessLayer();
        const int MaxFileBytes = 10 * 1024 * 1024;

        // Runs a procedure and wraps errors the same way for every action
        private IHttpActionResult Exec( string procedure, params object[] args)
        {
            try
            {
                DataTable dt = bl.BL_ExecuteParamSP(procedure, args);
                return Ok(JsonConvert.SerializeObject(dt));
            }
            catch (System.Data.SqlClient.SqlException ex) when (ex.Number == 50000)
            {
                // RAISERROR from the procedure (e.g. "Message is empty."): safe to show to the user
                return BadRequest(ex.Message);
            }
            catch (Exception ex)
            {
                bl.BL_WriteErrorMsginLog("MessageBox", procedure, ex.Message);
                // DeriveParameters throws InvalidOperationException ("... doesn't exist"); SQL error 2812 is the same case
                bool missing = (ex is System.Data.SqlClient.SqlException && ((System.Data.SqlClient.SqlException)ex).Number == 2812)
                               || (ex is InvalidOperationException && ex.Message.IndexOf("exist", StringComparison.OrdinalIgnoreCase) >= 0);
                if (missing)
                    return Content(System.Net.HttpStatusCode.InternalServerError,
                                   new { Message = "This feature is not set up in the database yet (" + procedure + " is missing). Please run the Message Box SQL script." });
                return Content(System.Net.HttpStatusCode.InternalServerError,
                               new { Message = "Message Box request failed. Please try again." });
            }
        }

        private static object DbVal(string s) { return string.IsNullOrEmpty(s) ? (object)DBNull.Value : s; }

        [HttpGet]
        [Route("api/messagebox/contacts")]
        public IHttpActionResult GetContacts( int UserID, string Search = "")
        {
            return Exec( "uspMsgGetContacts", UserID, Search ?? "");
        }

        [HttpGet]
        [Route("api/messagebox/conversations")]
        public IHttpActionResult GetConversations( int UserID, bool Archived = false)
        {
            return Exec( "uspMsgGetConversations", UserID, Archived);
        }

        [HttpGet]
        [Route("api/messagebox/direct")]
        public IHttpActionResult GetOrCreateDirect( int UserID, int OtherUserID)
        {
            if (UserID == OtherUserID) return BadRequest("Cannot start a chat with yourself.");
            return Exec( "uspMsgGetOrCreateDirect", UserID, OtherUserID);
        }

        [HttpPost]
        [Route("api/messagebox/creategroup")]
        public IHttpActionResult CreateGroup([FromBody] MessageGroupModel m)
        {
            if (m == null || string.IsNullOrWhiteSpace(m.Title)) return BadRequest("Group name is required.");
            return Exec("uspMsgCreateGroup", m.UserID, m.Title.Trim(), m.MemberIDs ?? "");
        }

        [HttpGet]
        [Route("api/messagebox/participants")]
        public IHttpActionResult GetParticipants( int UserID, int ConversationID)
        {
            return Exec( "uspMsgGetParticipants", UserID, ConversationID);
        }

        [HttpGet]
        [Route("api/messagebox/messages")]
        public IHttpActionResult GetMessages( int UserID, int ConversationID, long BeforeMessageID = 0, int PageSize = 50)
        {
            if (PageSize < 1 || PageSize > 200) PageSize = 50;
            return Exec( "uspMsgGetMessages", UserID, ConversationID, BeforeMessageID, PageSize);
        }

        [HttpGet]
        [Route("api/messagebox/receive")]
        public IHttpActionResult ReceiveMessages( int UserID, int ConversationID, long AfterMessageID = 0)
        {
            return Exec( "uspMsgGetNewMessages", UserID, ConversationID, AfterMessageID);
        }

        [HttpPost]
        [Route("api/messagebox/send")]
        public IHttpActionResult SendMessage([FromBody] MessageSendModel m)
        {
            if (m == null || m.ConversationID <= 0) return BadRequest("Conversation is required.");

            object fileData = DBNull.Value;
            string type = "TEXT";
            if (!string.IsNullOrEmpty(m.FileBase64))
            {
                byte[] bytes;
                try { bytes = Convert.FromBase64String(m.FileBase64); }
                catch (FormatException) { return BadRequest("Attachment data is invalid."); }
                if (bytes.Length > MaxFileBytes) return BadRequest("Attachment is larger than 10 MB.");
                fileData = bytes;
                type = (m.ContentType ?? "").StartsWith("image/", StringComparison.OrdinalIgnoreCase) ? "IMAGE" : "FILE";
            }
            else if (string.IsNullOrWhiteSpace(m.MessageText))
            {
                return BadRequest("Message is empty.");
            }

            return Exec("uspMsgSendMessage",
                m.UserID, m.ConversationID, DbVal(m.MessageText), type,
                DbVal(m.FileName), DbVal(m.ContentType), fileData,
                m.ReplyToMessageID.HasValue && m.ReplyToMessageID.Value > 0 ? (object)m.ReplyToMessageID.Value : DBNull.Value);
        }

        [HttpPost]
        [Route("api/messagebox/forward")]
        public IHttpActionResult ForwardAttachment([FromBody] MessageForwardModel m)
        {
            if (m == null || m.AttachmentID <= 0) return BadRequest("Attachment is required.");
            if (string.IsNullOrWhiteSpace(m.ToUserIDs)) return BadRequest("Select at least one user to forward to.");
            return Exec("uspMsgForwardAttachment", m.UserID, m.AttachmentID, m.ToUserIDs);
        }

        [HttpGet]
        [Route("api/messagebox/markread")]
        public IHttpActionResult MarkRead( int UserID, int ConversationID)
        {
            return Exec( "uspMsgMarkRead", UserID, ConversationID);
        }

        [HttpGet]
        [Route("api/messagebox/delete")]
        public IHttpActionResult DeleteMessage( int UserID, long MessageID)
        {
            return Exec( "uspMsgDeleteMessage", UserID, MessageID);
        }

        [HttpGet]
        [Route("api/messagebox/archive")]
        public IHttpActionResult Archive( int UserID, int ConversationID, bool IsArchived)
        {
            return Exec( "uspMsgArchiveConversation", UserID, ConversationID, IsArchived);
        }

        [HttpGet]
        [Route("api/messagebox/clear")]
        public IHttpActionResult Clear( int UserID, int ConversationID)
        {
            return Exec( "uspMsgClearConversation", UserID, ConversationID);
        }

        [HttpGet]
        [Route("api/messagebox/unreadtotal")]
        public IHttpActionResult UnreadTotal( int UserID)
        {
            return Exec( "uspMsgGetUnreadTotal", UserID);
        }

        // Pinned chats (max 3). Pin a direct chat by PinUserID, a group by ConversationID.
        [HttpGet]
        [Route("api/messagebox/pins")]
        public IHttpActionResult GetPins( int UserID)
        {
            return Exec( "uspMsgGetPins", UserID);
        }

        [HttpGet]
        [Route("api/messagebox/setpin")]
        public IHttpActionResult SetPin( int UserID, bool IsPinned, int PinUserID = 0, int ConversationID = 0)
        {
            if (PinUserID <= 0 && ConversationID <= 0) return BadRequest("Nothing to pin.");
            return Exec( "uspMsgSetPin", UserID,
                PinUserID > 0 ? (object)PinUserID : DBNull.Value,
                ConversationID > 0 && PinUserID <= 0 ? (object)ConversationID : DBNull.Value,
                IsPinned);
        }

        // Favourite messages (private to the user)
        [HttpGet]
        [Route("api/messagebox/setfavorite")]
        public IHttpActionResult SetFavorite( int UserID, long MessageID, bool IsFavorite)
        {
            return Exec( "uspMsgSetFavorite", UserID, MessageID, IsFavorite);
        }

        [HttpGet]
        [Route("api/messagebox/favorites")]
        public IHttpActionResult GetFavorites( int UserID, int ConversationID = 0)
        {
            return Exec( "uspMsgGetFavorites", UserID, ConversationID > 0 ? (object)ConversationID : DBNull.Value);
        }

        // MessageIDs in one conversation whose text or file name contains Search (newest first)
        [HttpGet]
        [Route("api/messagebox/search")]
        public IHttpActionResult SearchMessages( int UserID, int ConversationID, string Search)
        {
            Search = (Search ?? "").Trim();
            if (Search.Length == 0) return Ok("[]");
            if (Search.Length > 100) Search = Search.Substring(0, 100);
            return Exec( "uspMsgSearchMessages", UserID, ConversationID, Search);
        }

        // Returns ImgData (base64) of a user's profile image; empty list when the user has none
        [HttpGet]
        [Route("api/messagebox/userimage")]
        public IHttpActionResult GetUserImage( int UserID)
        {
            return Exec( "uspMsgGetUserImage", UserID);
        }

        // Returns FileName, ContentType and FileData (base64) for one attachment
        [HttpGet]
        [Route("api/messagebox/attachment")]
        public IHttpActionResult GetAttachment( int UserID, int AttachmentID)
        {
            return Exec( "uspMsgGetAttachment", UserID, AttachmentID);
        }
    }
}
