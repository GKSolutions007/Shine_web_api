using DocumentFormat.OpenXml.InkML;
using DocumentFormat.OpenXml.Office2010.Excel;
using DocumentFormat.OpenXml.Spreadsheet;
using DocumentFormat.OpenXml.Vml.Office;
using DocumentFormat.OpenXml.Wordprocessing;
using Microsoft.Win32;
using Newtonsoft.Json;
using SampWebApi.BuisnessLayer;
using SampWebApi.Models;
using SampWebApi.Utility;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Jpeg;
using SixLabors.ImageSharp.Processing;
using System;
using System.CodeDom;
using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.Configuration;
using System.Data;
using System.Data.SqlClient;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;
using System.Security.Permissions;
using System.Security.Policy;
using System.Web;
using System.Web.Helpers;
using System.Web.Http;
using System.Web.Http.Cors;
using System.Web.Services.Description;
using System.Windows.Forms;
using System.Xml;
using System.Xml.Serialization;
using Users = SampWebApi.Models.Users;

namespace SampWebApi.Controllers
{
    public class LoginController : ApiController
    {
        clsBusinessLayer bl = new clsBusinessLayer();
        // Lazy-evaluated: decryption only runs in actions that open a raw SqlConnection.
        private string _connectionString;
        private string connectionString
        {
            get
            {
                if (_connectionString == null)
                    _connectionString = SecretConfig.ConnectionString("Connections");
                return _connectionString;
            }
        }
        private DataTable dtUserInfo { get; set; }
        // Hash used when the user name does not exist, so a wrong user name takes as long as a
        // wrong password (otherwise response time reveals which user names exist).
        private static readonly Lazy<string> _dummyHash = new Lazy<string>(() => PasswordHasher.Hash(Guid.NewGuid().ToString()));

        /// <summary>
        /// Verifies a login password against tblUsers. Accepts PBKDF2 hashes and, for users not yet
        /// migrated, the legacy encrypted value; a legacy (or weaker) value is replaced with a new
        /// hash on success. Returns the stored value to pass to uspManageUsers mode 6, or null.
        /// </summary>
        private string VerifyLoginPassword(string userName, string password)
        {
            DataTable dt = bl.BL_ExecuteParamSP("uspGetUserCredential", userName);
            bool unused;
            if (dt.Rows.Count == 0)
            {
                PasswordHasher.Verify(password, _dummyHash.Value, out unused);
                return null;
            }
            else
            {
                dtUserInfo = dt;
            }
            foreach (DataRow row in dt.Rows)
            {
                string stored = row["Password"].ToString();
                bool needsRehash;
                if (!PasswordHasher.Verify(password, stored, out needsRehash)) continue;
                if (needsRehash)
                {
                    string newHash = PasswordHasher.Hash(password);
                    try
                    {
                        DataTable upd = bl.BL_ExecuteParamSP("uspSetUserPasswordHash", row["ID"], stored, newHash);
                        if (upd.Rows.Count > 0 && Convert.ToInt32(upd.Rows[0][0]) == 1)
                            stored = newHash;
                    }
                    catch (Exception ex)
                    {
                        // Login still succeeds with the legacy value; the upgrade is retried next time.
                        bl.BL_WriteErrorMsginLog("Login", "password hash upgrade", ex.Message);
                    }
                }
                return stored;
            }
            return null;
        }
        [CookieAuthorize]
        [HttpGet]
        [Route("api/signup/get")]
        public IHttpActionResult GetsignupData(string Mode, string Name)
        {
            try
            {
                if (Mode == "3" || Mode == "4")
                {
                    SqlConnection sqlConnection = new SqlConnection(connectionString);
                    sqlConnection.Open();
                    SqlCommand sqlCommand = new SqlCommand("uspManageUsers", sqlConnection);
                    sqlCommand.CommandType = CommandType.StoredProcedure;
                    sqlCommand.Parameters.AddWithValue("@Mode", Mode);
                    sqlCommand.Parameters.AddWithValue("@ID", Name);
                    sqlCommand.Parameters.AddWithValue("@UserName", "");
                    DataTable DDT = new DataTable();
                    SqlDataAdapter SDA = new SqlDataAdapter(sqlCommand);
                    SDA.Fill(DDT);
                    sqlConnection.Close();
                    List<Users> list = new List<Users>();
                    for (int i = 0; i < DDT.Rows.Count; i++)
                    {
                        string imgdata = null;
                        if (!string.IsNullOrEmpty(DDT.Rows[i]["ImgData"].ToString()))
                        {
                            byte[] photoBytes = (byte[])DDT.Rows[i]["ImgData"];
                            imgdata = Convert.ToBase64String(photoBytes);
                        }
                        list.Add(new Users
                        {
                            ID = DDT.Rows[i]["ID"].ToString(),
                            UserName = DDT.Rows[i]["UserName"].ToString(),
                            Active = DDT.Rows[i]["Active"].ToString(),
                            // Passwords are stored as one-way hashes and are never sent to the browser.
                            // The edit form leaves the field blank; blank on save keeps the current password.
                            Password = "",
                            Mobilenumber = DDT.Rows[i]["Mobilenumber"].ToString(),
                            EMailID = DDT.Rows[i]["EMailID"].ToString(),
                            RoleID = DDT.Rows[i]["RoleID"].ToString(),
                            RoleName = DDT.Rows[i]["RoleName"].ToString(),
                            PwdResetCount = DDT.Rows[i]["PwdResetCount"].ToString(),
                            PwdResetTime = DDT.Rows[i]["PwdResetTime"].ToString(),
                            LPin = DDT.Rows[i]["LPin"].ToString(),
                            UserID = DDT.Rows[i]["CBy"].ToString(),
                            CBy = DDT.Rows[i]["AUserName"].ToString(),
                            CDate = DDT.Rows[i]["LastActionTime"].ToString(),
                            UserImageData = imgdata
                        });
                    }
                    return Ok(list);
                }
                else if (Mode == "7")
                {
                    DataTable DDT = bl.BL_ExecuteParamSP("uspManageUsers", Mode, Name);
                    List<Salesman> list = new List<Salesman>();
                    for (int i = 0; i < DDT.Rows.Count; i++)
                    {
                        list.Add(new Salesman
                        {
                            ID = DDT.Rows[i]["ID"].ToString(),
                            Name = DDT.Rows[i]["Name"].ToString(),
                        });
                    }
                    return Ok(list);
                }
            }
            catch (Exception ex)
            {
                bl.BL_WriteErrorMsginLog("Login", "signup/get", ex.Message);
            }
            return Ok();
        }

        [HttpPost]
        [Route("api/signup/save")]
        public IHttpActionResult Savesignup(Users lstMaster)
        {
            try
            {
                if (lstMaster != null)
                {
                    // Without a signed-in session this endpoint is only the public sign-up page: it may
                    // create a new, inactive account with no role. Editing users (Mode 2) or choosing
                    // the role/active flag needs a signed-in user (the Users screen).
                    string signedInUserId;
                    if (!ApiAuth.TryAuthenticate(out signedInUserId))
                    {
                        if (lstMaster.Mode != "1")
                            return Content(HttpStatusCode.Unauthorized, new List<SaveMessage> { new SaveMessage { ID = "0", MsgID = "1", Message = "Please sign in again." } });
                        lstMaster.ID = "0";
                        lstMaster.RoleID = "0";
                        lstMaster.Active = "0";
                        lstMaster.UserID = "0";
                    }
                    //DataTable dt = bl.BL_ExecuteParamSP("uspManageUsers")
                    SqlConnection sqlConnection = new SqlConnection(connectionString);
                    sqlConnection.Open();
                    SqlCommand sqlCommand = new SqlCommand("uspManageUsers", sqlConnection);
                    sqlCommand.CommandType = CommandType.StoredProcedure;
                    // Store a one-way PBKDF2 hash. On edit (Mode 2) an empty password means
                    // "keep the current one" (uspManageUsers mode 2 keeps it when @Password is NULL).
                    bool noPassword = string.IsNullOrEmpty(lstMaster.Password);
                    if (noPassword && lstMaster.Mode != "2")
                    {
                        sqlConnection.Close();
                        return Ok(new List<SaveMessage> { new SaveMessage { ID = "0", MsgID = "1", Message = "Password should not be empty" } });
                    }
                    sqlCommand.Parameters.AddWithValue("@Mode", lstMaster.Mode);
                    sqlCommand.Parameters.AddWithValue("@ID", lstMaster.ID);
                    sqlCommand.Parameters.AddWithValue("@UserName", lstMaster.UserName);
                    sqlCommand.Parameters.AddWithValue("@Password", noPassword ? (object)DBNull.Value : PasswordHasher.Hash(lstMaster.Password));
                    sqlCommand.Parameters.AddWithValue("@Mobilenumber", lstMaster.Mobilenumber);
                    sqlCommand.Parameters.AddWithValue("@EMailID", lstMaster.EMailID);
                    sqlCommand.Parameters.AddWithValue("@RoleID", lstMaster.RoleID);
                    sqlCommand.Parameters.AddWithValue("@PwdResetCount", lstMaster.PwdResetCount);
                    sqlCommand.Parameters.AddWithValue("@PwdResetTime", lstMaster.PwdResetTime);
                    sqlCommand.Parameters.AddWithValue("@LPin", lstMaster.LPin);
                    sqlCommand.Parameters.AddWithValue("@Active", lstMaster.Active);
                    sqlCommand.Parameters.AddWithValue("@UserID", lstMaster.UserID);
                    DataTable DDT = new DataTable();
                    SqlDataAdapter SDA = new SqlDataAdapter(sqlCommand);
                    SDA.Fill(DDT);
                    sqlConnection.Close();
                    List<SaveMessage> list = new List<SaveMessage>();
                    if (DDT.Columns.Count == 1)
                    {
                        //Success message
                        list.Add(new SaveMessage()
                        {
                            ID = DDT.Rows[0][0].ToString(),
                            MsgID = "0",
                            Message = "Saved Successfully"
                        });
                    }
                    else
                    {
                        //Error message
                        list.Add(new SaveMessage()
                        {
                            ID = "0",
                            MsgID = "1",
                            Message = DDT.Rows[0][0].ToString(),
                        });
                    }
                    return Ok(list);
                }
            }
            catch (Exception ex)
            {
                bl.BL_WriteErrorMsginLog("Login", "signup/save", ex.Message);
            }
            return Ok();
        }
        [HttpGet]
        [Route("api/signup/sendaam")]
        public IHttpActionResult sendaam(string SiteLink, string ToEmailID, string ID)
        {
            try
            {
                SiteLink = HttpUtility.UrlDecode(clsEncryptDecrypt.Decrypt(SiteLink));
                string ALink = SiteLink + "Login/AACM?AAlk=" + HttpUtility.UrlEncode(ID);//clsEncryptDecrypt.Encrypt(ID)

                string subject = "Activate Your Account";
                string body = BuildActivationEmailBody(ALink, ID);

                bool Issend = bl.SendEmail(subject, body, ToEmailID, "gksolutions.work007@gmail.com");
                return Ok(Issend);
            }
            catch (Exception ex)
            {
                bl.BL_WriteErrorMsginLog("Login", "signup/sendaam", ex.Message);
            }
            return Ok();
        }
        private string BuildActivationEmailBody(string activationLink, string UserID)
        {
            string UserName = "";
            string UID = clsEncryptDecrypt.Decrypt(UserID);
            DataTable dtRes = bl.BL_ExecuteParamSP("uspManageUsers", 4, UID);
            if (dtRes.Rows.Count > 0)
            {
                UserName = dtRes.Rows[0][1].ToString();
            }
            return $@"
<!DOCTYPE html>
<html>
<head>
<meta charset='utf-8' />
<meta name='viewport' content='width=device-width, initial-scale=1.0'/>
</head>
<body style='margin:0;padding:0;background-color:#f4f6f8;font-family:Segoe UI, Arial, sans-serif;'>
  <table role='presentation' width='100%' cellpadding='0' cellspacing='0' style='background-color:#f4f6f8;padding:30px 0;'>
    <tr>
      <td align='center'>
        <table role='presentation' width='480' cellpadding='0' cellspacing='0' style='background-color:#ffffff;border-radius:8px;overflow:hidden;box-shadow:0 2px 8px rgba(0,0,0,0.06);'>
          
          <!-- Header -->
          <tr>
            <td style='background-color:#2563eb;padding:20px 32px;text-align:center;'>
              <span style='color:#ffffff;font-size:20px;font-weight:600;'>Welcome Aboard!</span>
            </td>
          </tr>

          <!-- Body -->
          <tr>
            <td style='padding:32px;'>
              <p style='font-size:16px;color:#1f2937;margin:0 0 16px 0;'>Hi <b>{UserName}</b>,</p>
              <p style='font-size:15px;color:#4b5563;line-height:1.6;margin:0 0 24px 0;'>
                Thank you for creating an account with us. To get started, please confirm your email address by activating your account below.
              </p>

              <!-- Button -->
              <table role='presentation' cellpadding='0' cellspacing='0' align='center' style='margin:0 auto 24px auto;'>
                <tr>
                  <td align='center' style='border-radius:6px;background-color:#2563eb;'>
                    <a href='{activationLink}' target='_blank'
                       style='display:inline-block;padding:14px 32px;font-size:15px;font-weight:600;color:#ffffff;text-decoration:none;border-radius:6px;'>
                      Activate Account
                    </a>
                  </td>
                </tr>
              </table>

              <p style='font-size:13px;color:#9ca3af;line-height:1.5;margin:0 0 8px 0;'>
                If the button above doesn't work, please contact our support team for assistance.
              </p>              
            </td>
          </tr>

          <!-- Footer -->
          <tr>
            <td style='background-color:#f9fafb;padding:16px 32px;text-align:center;border-top:1px solid #eef0f2;'>
              <p style='font-size:12px;color:#9ca3af;margin:0;'>&copy; {DateTime.Now.Year} GKBS. All rights reserved.</p>
            </td>
          </tr>

        </table>
      </td>
    </tr>
  </table>
</body>
</html>";
        }
        [CookieAuthorize]
        [HttpPost]
        [Route("api/signup/updateuser")]
        public IHttpActionResult Saveupdateuser()
        {
            try
            {
                var httpRequest = HttpContext.Current.Request;

                // Get normal form values
                string FormID = httpRequest.Form["FormID"];
                string nMode = httpRequest.Form["Mode"];
                string ID = httpRequest.Form["ID"];
                // The profile screen edits the signed-in user only (other users are edited on the
                // Users screen through signup/save). Without this anyone could change any user's
                // e-mail and then reset that user's password.
                string signedInUserId;
                if (!ApiAuth.TryAuthenticate(out signedInUserId) || string.IsNullOrEmpty(signedInUserId) || signedInUserId != (ID ?? "").Trim())
                    return Content(HttpStatusCode.Forbidden, new List<SaveMessage> { new SaveMessage { ID = "0", MsgID = "1", Message = "You can only update your own profile." } });
                string Name = httpRequest.Form["UserName"];
                string MobileNo = httpRequest.Form["Mobilenumber"];
                string Email = httpRequest.Form["EMailID"];
                string UserID = httpRequest.Form["UserID"];
                byte[] photoBytes = null;

                bool removePhoto = !string.IsNullOrEmpty(httpRequest.Form["RemovePhoto"]);

                if (!removePhoto && httpRequest.Files.Count > 0)
                {
                    var file = httpRequest.Files["UserPhoto"]; // must match frontend key

                    if (file != null && file.ContentLength > 0)
                    {
                        using (var image = SixLabors.ImageSharp.Image.Load(file.InputStream))
                        {
                            // OPTIONAL: Resize if too large
                            image.Mutate(x =>
                            {
                                x.Resize(new ResizeOptions
                                {
                                    Mode = ResizeMode.Max,
                                    Size = new Size(800, 800)
                                });

                                // Flatten transparency over white background
                                x.BackgroundColor(SixLabors.ImageSharp.Color.White);
                            });

                            using (var ms = new MemoryStream())
                            {
                                var encoder = new JpegEncoder
                                {
                                    Quality = 75 // 0-100 (lower = more compression)
                                };

                                image.Save(ms, encoder);
                                photoBytes = ms.ToArray();
                            }
                        }
                    }
                }
                // ✅ Save into SQL Server
                using (SqlConnection con = new SqlConnection(connectionString))
                {
                    string query;

                    if (removePhoto)
                    {
                        // Explicitly clear the photo field
                        query = @"UPDATE tblUsers 
                  SET UserName=@Name,
                      Mobilenumber=@MobileNo,
                      EMailID=@Email,
                      ImgData=NULL
                  WHERE ID = @ID";
                    }
                    else if (photoBytes != null)
                    {
                        query = @"UPDATE tblUsers 
              SET UserName=@Name,
                  Mobilenumber=@MobileNo,
                  EMailID=@Email,
                  ImgData=@UserPhoto
              WHERE ID = @ID";
                    }
                    else
                    {
                        query = @"UPDATE tblUsers 
              SET UserName=@Name,
                  Mobilenumber=@MobileNo,
                  EMailID=@Email
              WHERE ID = @ID";
                    }

                    using (SqlCommand cmd = new SqlCommand(query, con))
                    {
                        cmd.Parameters.AddWithValue("@ID", ID);
                        cmd.Parameters.AddWithValue("@Name", Name);
                        cmd.Parameters.AddWithValue("@MobileNo", MobileNo);
                        cmd.Parameters.AddWithValue("@Email", Email);

                        // ✅ Save Photo (varbinary)
                        if (photoBytes != null)
                        {
                            cmd.Parameters.Add("@UserPhoto", SqlDbType.VarBinary).Value = photoBytes;
                        }

                        con.Open();
                        cmd.ExecuteNonQuery();
                        con.Close();
                    }
                }
                List<SaveMessage> list = new List<SaveMessage>();
                list.Add(new SaveMessage()
                {
                    ID = ID,
                    MsgID = "0",
                    Message = "Saved Successfully",
                });
                return Ok(list);
            }
            catch (Exception ex)
            {
                bl.BL_WriteErrorMsginLog("Login", "signup/updateuser", ex.Message);
            }
            return Ok();

        }
        /// <summary>
        ///   ###############################
        ///   #####  Login Response Mode ####
        ///   ###############################
        /// 
        /// Mode = 1 : Valid Login
        /// Mode = 2 : New Device Detect(New device OTP Send)
        /// Mode = 3 : E-Mail Failed or Role Not assign
        /// Mode = 4 : Lisense Expired
        /// Mode = 5 : Duplicate Login
        /// Mode = 6 : Login Exceed
        /// Mode = 7 : Login Attemp failures
        /// 
        /// </summary>
        /// <param name="UserName"></param>
        /// <param name="Password"></param>
        /// <param name="DeviceID"></param>
        /// <param name="Latitude"></param>
        /// <param name="Longitude"></param>
        /// <param name="Pincode"></param>
        /// <returns></returns>
        [HttpGet]
        [Route("api/login/get")]
        public IHttpActionResult GetloginData(string UserName, string Password, string DeviceID,
            string Latitude, string Longitude, string Pincode)
        {
            try
            {
                if (!string.IsNullOrEmpty(UserName) && !string.IsNullOrEmpty(Password))
                {
                    // Verify the password in C# (PBKDF2; legacy values are upgraded to a hash here),
                    // then load the user row with the verified stored value exactly as before.
                    string storedPassword = VerifyLoginPassword(UserName, Password);
                    DataTable DDT = storedPassword == null
                        ? new DataTable()
                        : bl.BL_ExecuteParamSP("uspManageUsers", 6, 0, UserName, storedPassword);
                    List<Users> list = new List<Users>();
                    if (DDT.Rows.Count > 0)
                    {
                        if (string.IsNullOrEmpty(DDT.Rows[0]["RoleID"].ToString()) || DDT.Rows[0]["RoleID"].ToString() == "0")
                        {
                            list.Add(new Users
                            {
                                Mode = "3",
                                ResponseMessage = "Role not assigned. Contact admin."
                            });
                            return Ok(list);
                        }


                        DataTable dtDevData = bl.BL_ExecuteParamSP("uspValidateDevice", 1, DeviceID, DDT.Rows[0]["ID"].ToString());
                        if (dtDevData.Rows.Count > 0 || DDT.Rows[0]["ID"].ToString() == "1")//Device already exists
                        {
                            string IsDevActive = "0";
                            if (DDT.Rows[0]["ID"].ToString() == "1")
                            {
                                IsDevActive = "1";
                            }
                            else
                            {
                                IsDevActive = dtDevData.Rows[0]["Active"].ToString();
                            }
                            if (IsDevActive == "1")
                            {
                                DateTime dtExpiryDate = Convert.ToDateTime(clsEncryptDecrypt.Decrypt(DDT.Rows[0]["ExpiryDate"].ToString()));
                                if (dtExpiryDate >= DateTime.Today)
                                {
                                    if (dtDevData.Rows.Count == 0 && DDT.Rows[0]["ID"].ToString() == "1")
                                    {
                                        DataTable dtNewDevData = bl.BL_ExecuteParamSP("uspValidateDevice", 2, DeviceID, DDT.Rows[0]["ID"].ToString(),
                                    "Browser", Latitude, Longitude, Pincode);
                                    }
                                    int webdevcount = bl.BL_nValidation(clsEncryptDecrypt.Decrypt(DDT.Rows[0]["WebDevices"].ToString()));
                                    DataTable dtWDC = bl.BL_ExecuteParamSP("uspValidateDevice", 8, webdevcount, DDT.Rows[0]["ID"].ToString());
                                    if(dtWDC.Rows.Count > 0)
                                    {
                                        list.Add(new Users
                                        {
                                            Mode = "6",
                                            ResponseMessage = dtWDC.Rows[0][0].ToString(),
                                            ID = DDT.Rows[0]["ID"].ToString()
                                        });
                                        return Ok(list);
                                    }
                                    DataTable dtAL = bl.BL_ExecuteParamSP("uspValidateDevice", 6, null, DDT.Rows[0]["ID"].ToString());
                                    if (dtAL.Rows.Count > 0 && DDT.Rows[0]["ID"].ToString() != "1")
                                    {
                                        list.Add(new Users
                                        {
                                            Mode = "5",
                                            ResponseMessage = "User already logged in another location",
                                            ID = DDT.Rows[0]["ID"].ToString()
                                        });
                                        return Ok(list);
                                    }

                                    //validate exipiry with Webservice
                                    #region Web Service check
                                    DataTable dtCompanydata = bl.BL_ExecuteSqlQuery("select * from tblCompanyRegistration");
                                    string strWebExpDate = dtCompanydata.Rows[0]["ExpiryDate"].ToString();
                                    DateTime WebExpDate = Convert.ToDateTime(clsEncryptDecrypt.Decrypt(strWebExpDate));
                                    if (WebExpDate.Date <= DateTime.Today.AddDays(3))
                                    {
                                        string WebServiceURL = ConfigurationManager.AppSettings["Webservicekey"];
                                        object rtnKeyValue = new object();
                                        Random Rkey = new Random();
                                        string secretToken = Convert.ToString(Rkey.Next(10000, 99999));
                                        var servicekey = dtCompanydata.Rows[0]["CompanyCode"].ToString() + "-" + secretToken;
                                        string requestkey = clsEncryptDecrypt.Encrypt(servicekey);
                                        object[] arr = new object[1] { requestkey };
                                        try
                                        {
                                            rtnKeyValue = WSProxy.CallWebService(clsEncryptDecrypt.Decrypt(WebServiceURL), "GkService", "ValidateDetailswebshine", arr);//GetRenewalDatefromWEB
                                            if (rtnKeyValue != null)//DateTime.TryParse(Convert.ToString(rtnKeyValue), out dDate)
                                            {
                                                DataTable dtTable = new DataTable();
                                                string xml = GetXMLFromObject(rtnKeyValue);
                                                dtTable = ConvXMLtoDataTable(xml);
                                                if (dtTable.Rows.Count > 0)
                                                {
                                                    if (dtTable.Columns.Count > 1)
                                                    {
                                                        if (secretToken == clsEncryptDecrypt.Decrypt(dtTable.Rows[0][5].ToString()))
                                                        {
                                                            string expdate = clsEncryptDecrypt.Decrypt(dtTable.Rows[0][1].ToString());
                                                            string[] strDatesplit = expdate.Split(new char[] { '/' });
                                                            //change dd/MM/yyyy to yyyy-MM-dd
                                                            string ConvDate = (strDatesplit[2] + "-" + strDatesplit[1] + "-" + strDatesplit[0]);
                                                            string EncConvDate = clsEncryptDecrypt.Encrypt(ConvDate);

                                                            bl.BL_ExecuteParamSP("uspUpdateCompanyExpiryDetails", dtCompanydata.Rows[0]["CompanyCode"].ToString(), EncConvDate,
                                                                dtTable.Rows[0][3].ToString(), dtTable.Rows[0][4].ToString());
                                                        }
                                                        else
                                                        {
                                                            list.Add(new Users
                                                            {
                                                                Mode = "7",
                                                                ResponseMessage = "Service : Unauthorized Secret Token"
                                                            });
                                                            return Ok(list);
                                                        }
                                                    }
                                                    else
                                                    {
                                                        list.Add(new Users
                                                        {
                                                            Mode = "7",
                                                            ResponseMessage = "Service : Company Deatail not found in GKBS Server"
                                                        });
                                                        return Ok(list);
                                                    }
                                                }
                                            }
                                            else
                                            {
                                                list.Add(new Users
                                                {
                                                    Mode = "7",
                                                    ResponseMessage = "Service : Invalid Service Keys"
                                                });
                                                return Ok(list);
                                            }
                                            //GKSShineBL.BL_ExecuteSqlQuery("UPDATE tblCompanyRegistration  SET column6 = '" + GKSShineBL.BL_Encrypt(strResult.ToString()) + "'");
                                            //RegistryKey RegGKS = Registry.CurrentUser.OpenSubKey(@"Software\GKS\" + cmpcode, true);
                                            //RegGKS.SetValue("Key3", GKSShineBL.BL_Encrypt(Convert.ToString(DateTime.Today.AddDays(15).ToShortDateString())));
                                        }
                                        catch (Exception ex)
                                        {
                                            bl.BL_WriteErrorMsginLog("Login", "Login - Service hit", ex.Message);
                                        }
                                    }
                                    #endregion

                                    DateTime dtClssTKDate = Convert.ToDateTime(DDT.Rows[0]["UpdateClsDate"].ToString());
                                    if (dtClssTKDate.Date != DateTime.Today)
                                    {
                                        bl.bl_Transaction(1);
                                        bl.bl_ManageTrans("uspUpdateClsStockRepost", 2);
                                        bl.bl_Transaction(2);
                                    }
                                    //Insert Login time
                                    var Sessionidcookie = HttpContext.Current.Request.Cookies["ASP.NET_SessionId"];
                                    if (Sessionidcookie != null)
                                    {
                                        bl.BL_ExecuteParamSP("uspSaveLoginHistory", 1, DDT.Rows[0]["ID"].ToString(), Sessionidcookie.Value,
                                        Latitude, Longitude);
                                    }
                                    DataTable dtAppconfig = bl.BL_ExecuteParamSP("uspManageApplicationConfig", 1);
                                    int ThemeID = bl.BL_nValidation(dtAppconfig.Rows[0]["ThemeID"].ToString());
                                    DataTable DTTHEME = bl.BL_ExecuteParamSP("uspManageColorSettings", 1, ThemeID);
                                    string ThemeJson = JsonConvert.SerializeObject(DTTHEME);
                                    DataTable DDTFilterData = bl.BL_ExecuteParamSP("uspGetFilterDates");
                                    string FilterData = JsonConvert.SerializeObject(DDTFilterData);
                                    DataTable dtPermission = bl.BL_ExecuteParamSP("uspMenuPermission", 2, DDT.Rows[0]["RoleID"].ToString(), DDT.Rows[0]["ID"].ToString());
                                    dtPermission.TableName = "UserMenus";
                                    string MenusData = JsonConvert.SerializeObject(dtPermission);
                                    bl.BL_ExecuteParamSP("uspManageUsers", 11, DDT.Rows[0]["ID"].ToString());

                                    DataTable dtrefNos = bl.BL_ExecuteParamSP("uspManageApplicationConfig", 11);
                                    string RefnoData= JsonConvert.SerializeObject(dtrefNos);
                                    list.Add(new Users
                                    {
                                        Mode = "1",
                                        ID = DDT.Rows[0]["ID"].ToString(),
                                        UserName = DDT.Rows[0]["UserName"].ToString(),
                                        Active = DDT.Rows[0]["Active"].ToString(),
                                        //Password = DDT.Rows[0]["Password"].ToString(),
                                        Mobilenumber = DDT.Rows[0]["Mobilenumber"].ToString(),
                                        EMailID = DDT.Rows[0]["EMailID"].ToString(),
                                        RoleID = DDT.Rows[0]["RoleID"].ToString(),
                                        PwdResetCount = DDT.Rows[0]["PwdResetCount"].ToString(),
                                        PwdResetTime = DDT.Rows[0]["PwdResetTime"].ToString(),
                                        LPin = DDT.Rows[0]["LPin"].ToString(),
                                        UserID = DDT.Rows[0]["CBy"].ToString(),
                                        ThemeData = ThemeJson,
                                        FilterDatelist = FilterData,
                                        Menuslist = MenusData,
                                        RefNoMandDocs = RefnoData,
                                        ResponseMessage = "Login Successful"
                                    });
                                    var authToken = TokenHelper.GenerateToken(DDT.Rows[0]["ID"].ToString(), DeviceID);
                                    var refreshToken = TokenHelper.GenerateRefreshToken(DDT.Rows[0]["ID"].ToString(), authToken, DeviceID);

                                }
                                else
                                {
                                    list.Add(new Users
                                    {
                                        Mode = "4",
                                        ResponseMessage = "License Expired. Contact Admin"
                                    });
                                }
                            }
                            else
                            {
                                DataTable dtCompData = bl.BL_ExecuteParamSP("uspValidateDevice", 4);
                                string ToEmail = dtCompData.Rows[0]["Email"].ToString();
                                string CompName = dtCompData.Rows[0]["CompanyName"].ToString();
                                string CompCode = dtCompData.Rows[0]["CompanyCode"].ToString();
                                string CCMail = dtCompData.Rows[0]["CCEmail"].ToString();
                                string LoginUserName = DDT.Rows[0]["UserName"].ToString();
                                // Use cryptographically secure RNG — System.Random is clock-seeded
                                // and can produce the same OTP for concurrent requests.
                                int OTP;
                                using (var rng = new System.Security.Cryptography.RNGCryptoServiceProvider())
                                {
                                    byte[] bytes = new byte[4];
                                    rng.GetBytes(bytes);
                                    OTP = 100000 + (int)(BitConverter.ToUInt32(bytes, 0) % 900000);
                                }
                                #region Body Mail Content
                                string locationHtml = (!string.IsNullOrWhiteSpace(Latitude) && !string.IsNullOrWhiteSpace(Longitude)) ? $@"<a href=""https://www.google.com/maps?q={Latitude},{Longitude}"" target=""_blank"">Open Location </a>" : "Location Not Found";
                                string MailBody = GetDeviceVerificationMailBody("Device", LoginUserName, OTP.ToString(), CompCode, CompName, locationHtml);
                                #endregion
                                bool Issend = bl.SendEmail("Device Verification OTP - "+ CompCode, MailBody,
                                    //"Dear " + CompName + ", OTP for Device Verification <b>" + OTP.ToString() + "</b>", 
                                    ToEmail, CCMail);
                                if (Issend)
                                {
                                    int OTPID = 0;
                                    DataTable dtOTP = bl.BL_ExecuteParamSP("uspManageOTP", 1, 0, "DeviceVerify", OTP, DDT.Rows[0]["ID"].ToString());
                                    if (dtOTP.Rows.Count > 0)
                                    {
                                        OTPID = Convert.ToInt32(dtOTP.Rows[0][0].ToString());
                                    }
                                    list.Add(new Users
                                    {
                                        Mode = "2",
                                        ID = OTPID.ToString(),// DDT.Rows[0]["ID"].ToString(),
                                        UserID = DDT.Rows[0]["ID"].ToString(),
                                        EMailID = ToEmail,
                                        ResponseMessage = "OTP Send to this Email ID (" + ToEmail + ")"
                                    });
                                }
                                else
                                {
                                    list.Add(new Users
                                    {
                                        Mode = "3",
                                        ResponseMessage = "OTP E-Mail is not sending. Please check E-mail ID and try again"
                                    });
                                }
                            }
                        }
                        else//New Device
                        {
                            DataTable dtNewDevData = bl.BL_ExecuteParamSP("uspValidateDevice", 2, DeviceID, DDT.Rows[0]["ID"].ToString(),
                                "Browser", Latitude, Longitude, Pincode);
                            DataTable dtCompData = bl.BL_ExecuteParamSP("uspValidateDevice", 4);
                            string ToEmail = dtCompData.Rows[0]["Email"].ToString();
                            string CompName = dtCompData.Rows[0]["CompanyName"].ToString();
                            string CompCode = dtCompData.Rows[0]["CompanyCode"].ToString();
                            string CCMail = dtCompData.Rows[0]["CCEmail"].ToString();
                            string LoginUserName = DDT.Rows[0]["UserName"].ToString();
                            // Use cryptographically secure RNG — System.Random is clock-seeded
                            // and can produce the same OTP for concurrent requests.
                            int OTP;
                            using (var rng = new System.Security.Cryptography.RNGCryptoServiceProvider())
                            {
                                byte[] bytes = new byte[4];
                                rng.GetBytes(bytes);
                                OTP = 100000 + (int)(BitConverter.ToUInt32(bytes, 0) % 900000);
                            }
                            #region Body Mail Content
                            string locationHtml = (!string.IsNullOrWhiteSpace(Latitude) &&
    !string.IsNullOrWhiteSpace(Longitude)) ? $@"<a href=""https://www.google.com/maps?q={Latitude},{Longitude}"" target=""_blank""> Open Location </a>" : "Location Not Found";
                           
                            string MailBody = GetDeviceVerificationMailBody("Device", LoginUserName, OTP.ToString(), CompCode, CompName, locationHtml);
                            #endregion
                            bool Issend = bl.SendEmail("Device Verification OTP - " + CompCode, MailBody,
                                //"Dear " + CompName + ", OTP for Device Verification <b>" + OTP.ToString() + "</b>", 
                                ToEmail, CCMail);
                            if (Issend)
                            {
                                int OTPID = 0;
                                DataTable dtOTP = bl.BL_ExecuteParamSP("uspManageOTP", 1, 0, "DeviceVerify", OTP, DDT.Rows[0]["ID"].ToString());
                                if (dtOTP.Rows.Count > 0)
                                {
                                    OTPID = Convert.ToInt32(dtOTP.Rows[0][0].ToString());
                                }
                                list.Add(new Users
                                {
                                    Mode = "2",
                                    ID = OTPID.ToString(),// DDT.Rows[0]["ID"].ToString(),
                                    UserID = DDT.Rows[0]["ID"].ToString(),
                                    EMailID = ToEmail,
                                    ResponseMessage = "OTP Send to this Email ID (" + ToEmail + ")"
                                });
                            }
                            else
                            {
                                list.Add(new Users
                                {
                                    Mode = "3",
                                    ResponseMessage = "OTP E-Mail is not sending. Please check E-mail ID and try again"
                                });
                            }

                        }
                        return Ok(list);
                    }
                    else
                    {
                        if (dtUserInfo != null && dtUserInfo.Rows.Count > 0)
                        {
                            DataTable dtValidcredential =  bl.BL_ExecuteParamSP("uspManageUsers", 10, dtUserInfo.Rows[0]["ID"]);
                            if(dtValidcredential != null && dtValidcredential.Rows.Count > 0)
                            {
                                list.Add(new Users
                                {
                                    Mode = "7",
                                    ResponseMessage = dtValidcredential.Rows[0][0].ToString()
                                });
                                return Ok(list);
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                var stackTrace = new StackTrace(ex, true);
                var frame = stackTrace.GetFrames()?
                                    .FirstOrDefault(f => f.GetFileLineNumber() > 0);

                int lineNumber = frame?.GetFileLineNumber() ?? 0;
                string fileName = frame?.GetFileName() ?? "";
                string methodName = frame?.GetMethod()?.Name ?? "";

                string errorDetails =
                    "Error Msg : " + ex.Message +
                    " , Line: " + lineNumber +
                    " , File: " + fileName +
                    " , Method: " + methodName +
                    " , StackTrace: " + ex.StackTrace;

                bl.BL_WriteErrorMsginLog("Login", "login/get", errorDetails);
            }
            return Ok();
        }
        public static string GetXMLFromObject(object obj)
        {
            XmlSerializer xmlSerializer = new XmlSerializer(obj.GetType());
            StringWriter stringWriter = new StringWriter();
            XmlWriter xmlWriter = new XmlTextWriter(stringWriter);
            xmlSerializer.Serialize(xmlWriter, obj);
            return stringWriter.ToString();
        }
        public DataTable ConvXMLtoDataTable(string xmlData)
        {
            StringReader theReader = new StringReader(xmlData);
            DataSet theDataSet = new DataSet();
            //theDataSet.Tables.Add();
            theDataSet.ReadXml(theReader);

            return theDataSet.Tables[0];
        }
        public static object GetObjectFromXML(string xml, Type objType)
        {
            StringReader stringReader = new StringReader(xml);
            XmlReader xmlReader = new XmlTextReader(stringReader);
            XmlSerializer xmlSerializer = new XmlSerializer(objType);
            return xmlSerializer.Deserialize(xmlReader);
        }
        private static string GetDeviceVerificationMailBody(string OTPType,string loginUserName,string otp,string compCode,string compName,string locationHtml)
        {
            return $@"
<html>
<body style='margin:0;padding:0;background-color:#f4f6f9;font-family:Segoe UI,Arial,sans-serif;'>

<div style='max-width:600px;margin:10px auto;background:#ffffff;
            border-radius:10px;overflow:hidden;
            box-shadow:0 2px 10px rgba(0,0,0,0.08);'>

    <div style='background:#0d6efd;padding:10px;text-align:center;color:#ffffff;'>
        <h2 style='margin:0;'>{OTPType} Verification</h2>
    </div>

    <div style='padding:15px;'>

        <p style='font-size:15px;color:#333;margin-top:0;'>
            Dear <b>{loginUserName}</b>,
        </p>

        <p style='font-size:14px;color:#555;line-height:1.6;'>
            A {OTPType} verification request has been initiated for your account.
            Please use the OTP below to complete the verification process.
        </p>

        <div style='background:#f8f9fa;
                    border:2px dashed #0d6efd;
                    border-radius:8px;
                    text-align:center;
                    padding:20px;
                    margin:15px 0;'>

            <div style='font-size:12px;color:#6c757d;letter-spacing:1px;'>
                ONE-TIME PASSWORD (OTP)
            </div>

            <div style='font-size:32px;
                        font-weight:700;
                        color:#0d6efd;
                        letter-spacing:5px;
                        margin-top:10px;'>
                {otp}
            </div>
        </div>

        <table style='width:100%;border-collapse:collapse;font-size:14px;'>
            <tr>
                <td style='padding:8px 0;color:#666;width:35%;'><b>Company Code</b></td>
                <td style='padding:8px 0;color:#333;'>{compCode}</td>
            </tr>
            <tr>
                <td style='padding:8px 0;color:#666;'><b>Company Name</b></td>
                <td style='padding:8px 0;color:#333;'>{compName}</td>
            </tr>
            <tr>
                <td style='padding:8px 0;color:#666;'><b>User Name</b></td>
                <td style='padding:8px 0;color:#333;'>{loginUserName}</td>
            </tr>
            <tr>
                <td style='padding:8px 0;color:#666;'><b>Location</b></td>
                <td style='padding:8px 0;color:#333;'>{locationHtml}</td>
            </tr>
        </table>

        <div style='margin-top:10px;
                    padding:12px;
                    background:#fff3cd;
                    border-left:4px solid #ffc107;
                    color:#856404;
                    font-size:13px;'>
            * 🔐 OTP is valid for 10 minutes only. Please enter the OTP before it expires. Request a new OTP if it expires.<br/>
            * Please do not share this OTP with anyone. If you did not request this verification,
            contact your system administrator immediately.
        </div>

        <p style='margin-top:15px;color:#555;font-size:14px;'>
            Regards,<br/>
            <b>{compName}</b>
        </p>

    </div>

    <div style='background:#f8f9fa;
                padding:15px;
                text-align:center;
                font-size:12px;
                color:#888;'>
        This is an automated email. Please do not reply.
    </div>

</div>
</body>
</html>";
        }
        [HttpGet]
        [Route("api/login/otpverify")]
        public IHttpActionResult loginotpverify(string OTPID, string UserID, string DeviceID, string OTP,
            string Latitude, string Longitude, string Pincode,string OTPType)
        {
            try
            {
                var list = new List<object>();
                DataTable dtOTP = bl.BL_ExecuteParamSP("uspManageOTP", 2, OTPID, null, OTP);
                if (dtOTP.Rows.Count > 0)
                {
                    if(dtOTP.Columns.Count == 1)
                    {
                        list.Add(new
                        {
                            MsgID = "11",
                            Message = dtOTP.Rows[0][0].ToString()
                        });
                        return Ok(list);
                    }
                    DataTable dtNewDevData = bl.BL_ExecuteParamSP("uspValidateDevice", 3, DeviceID, UserID,
                                "Browser", Latitude, Longitude, Pincode);
                    if (OTPType == "device")
                    {
                        int webdevcount = bl.BL_nValidation(clsEncryptDecrypt.Decrypt(dtOTP.Rows[0]["WebDevices"].ToString()));
                        DataTable dtWDC = bl.BL_ExecuteParamSP("uspValidateDevice", 8, webdevcount, UserID);
                        if (dtWDC.Rows.Count > 0)
                        {
                            list.Add(new
                            {
                                MsgID = "4",
                                Message = dtWDC.Rows[0][0].ToString(),
                                ID = UserID
                            });
                            return Ok(list);
                        }

                        DataTable dtAL = bl.BL_ExecuteParamSP("uspValidateDevice", 6, null, UserID);
                        if (dtAL.Rows.Count > 0)
                        {
                            list.Add(new
                            {
                                MsgID = "2",
                                ID = UserID.ToString(),
                                Message = "User already logged another location",
                            });
                            return Ok(list);
                        }
                    }
                    if (OTPType == "user")
                        bl.BL_ExecuteParamSP("uspValidateDevice", 7, null, UserID);//reset already loggedin 
                    //Token assign
                    var authToken = TokenHelper.GenerateToken(UserID, DeviceID);
                    var tkn = HttpContext.Current.Request.Cookies["ASP.NET_SessionId"];
                    var refreshToken = TokenHelper.GenerateRefreshToken(UserID, authToken, DeviceID);

                    //Insert Login time
                    bl.BL_ExecuteParamSP("uspSaveLoginHistory", 1, UserID, tkn.Value, Latitude, Longitude);

                    DataTable dtAppconfig = bl.BL_ExecuteParamSP("uspManageApplicationConfig", 1);
                    int ThemeID = bl.BL_nValidation(dtAppconfig.Rows[0]["ThemeID"].ToString());
                    DataTable DTTHEME = bl.BL_ExecuteParamSP("uspManageColorSettings", 1, ThemeID);
                    string ThemeJson = JsonConvert.SerializeObject(DTTHEME);
                    DataTable DDTFilterData = bl.BL_ExecuteParamSP("uspGetFilterDates");
                    string FilterData = JsonConvert.SerializeObject(DDTFilterData);
                    DataTable dtRes = bl.BL_ExecuteParamSP("uspManageUsers", 4, UserID);
                    string RID = dtRes.Rows[0]["RoleID"].ToString();
                    DataTable dtPermission = bl.BL_ExecuteParamSP("uspMenuPermission", 2, RID, UserID);
                    dtPermission.TableName = "UserMenus";
                    string MenusData = JsonConvert.SerializeObject(dtPermission);
                    DataTable dtrefNos = bl.BL_ExecuteParamSP("uspManageApplicationConfig", 11);
                    string RefnoData = JsonConvert.SerializeObject(dtrefNos);
                    list.Add(new
                    {
                        MsgID = "0",
                        ID = UserID.ToString(),
                        Message = "OTP Verified Successfully",
                        ThemeData = ThemeJson,
                        Menuslist = MenusData,
                        RefNoMandDocs = RefnoData,
                        FilterDatelist = FilterData,
                    });
                }
                else
                {
                    list.Add(new
                    {
                        MsgID = "1",
                        Message = "Invalid OTP"
                    });
                }
                return Ok(list);
            }
            catch (Exception ex)
            {
                bl.BL_WriteErrorMsginLog("Login", "login/otpverify", ex.Message);
            }
            return Ok();
        }
        [HttpGet]
        [Route("api/validateuser")]
        public IHttpActionResult resetlogin(string ID, string Latitude, string Longitude)
        {
            try
            {
                var list = new List<object>();
                DataTable dtRes = bl.BL_ExecuteParamSP("uspManageUsers", 4, ID);

                DataTable dtCompData = bl.BL_ExecuteParamSP("uspValidateDevice", 4);
                string ToEmail = dtCompData.Rows[0]["Email"].ToString();
                string CompName = dtCompData.Rows[0]["CompanyName"].ToString();
                string CompCode = dtCompData.Rows[0]["CompanyCode"].ToString();
                string CCMail = dtCompData.Rows[0]["CCEmail"].ToString();
                string LoginUserName = dtRes.Rows[0]["UserName"].ToString();
                string LoginUserEmail = dtRes.Rows[0]["EMailID"].ToString();
                string OTP = NewOtp();   // cryptographic RNG (System.Random is predictable)
                
                string locationHtml = (!string.IsNullOrWhiteSpace(Latitude) &&
    !string.IsNullOrWhiteSpace(Longitude))
    ? $@"<a href=""https://www.google.com/maps?q={Latitude},{Longitude}"" target=""_blank"">
Open Location </a>"
    : "Location Not Found";

                string MailBody = GetDeviceVerificationMailBody("User", LoginUserName, OTP.ToString(), CompCode, CompName, locationHtml);
                bool Issend = bl.SendEmail("User Verification OTP - " + CompCode, MailBody,
                    ToEmail, CCMail, LoginUserEmail);
                if (Issend)
                {
                    int OTPID = 0;
                    DataTable dtOTP = bl.BL_ExecuteParamSP("uspManageOTP", 1, 0, "UserVerify", OTP, ID);
                    if (dtOTP.Rows.Count > 0)
                    {
                        OTPID = Convert.ToInt32(dtOTP.Rows[0][0].ToString());
                    }
                    list.Add(new
                    {
                        Mode = "2",
                        ID = OTPID.ToString(),// DDT.Rows[0]["ID"].ToString(),
                        UserID = ID,
                        EMailID = ToEmail,
                        ResponseMessage = "OTP Send to this Email ID (" + ToEmail + (!string.IsNullOrEmpty(LoginUserEmail) ? ", " + LoginUserEmail : "") + ")"
                    });
                    return Ok(list);
                }
                else
                {
                    list.Add(new
                    {
                        Mode = "3",
                        ResponseMessage = "OTP E-Mail is not sending. Please check E-mail ID and try again"
                    });
                    return Ok(list);
                }
            }
            catch(Exception ex)
            {
                bl.BL_WriteErrorMsginLog("Login", "validateuser", ex.Message);
            }
            return Ok();
        }
        [HttpGet]
        [Route("api/resetlogin_old")]
        public IHttpActionResult resetlogin_old(string token,string sessionid)
        {
            try
            {
                bl.BL_ExecuteParamSP("uspUpdateRefreshToken", 2, token);
                bl.BL_ExecuteParamSP("uspSaveLoginHistory", 2, 0, sessionid);
            }
            catch (Exception ex)
            {
                bl.BL_WriteErrorMsginLog("Login", "resetlogin", ex.Message);
            }
            return Ok();
        }
        [HttpGet]
        [Route("api/resetlogin")]
        public IHttpActionResult resetlogin()
        {
            try
            {
                var token = HttpContext.Current.Request.Headers["X-Auth-Token"];
                
                var sessionid = HttpContext.Current.Request.Headers["X-Session-Id"];
                bl.BL_ExecuteParamSP("uspUpdateRefreshToken", 2, token);
                bl.BL_ExecuteParamSP("uspSaveLoginHistory", 2, 0, sessionid);
            }
            catch (Exception ex)
            {
                bl.BL_WriteErrorMsginLog("Login", "resetlogin", ex.Message);
            }
            return Ok();
        }
        [HttpGet]
        [Route("api/forgotpassword/validate")]
        public IHttpActionResult GetFGuserData(string UserName, string Email)
        {
            try
            {

                List<Users> list = new List<Users>();
                if (string.IsNullOrWhiteSpace(UserName) || string.IsNullOrWhiteSpace(Email))
                    return Ok(list);
                // The OTP is kept on the server (only its hash is stored) and is never sent back to the
                // browser: the browser used to receive it and compare it itself, so anyone could skip it.
                string otp = NewOtp();
                DataTable dtOtp = bl.BL_ExecuteParamSP("uspPasswordResetOtp", 1, UserName, Email, PasswordHasher.Hash(otp));
                if (dtOtp.Rows.Count > 0 && Convert.ToInt32(dtOtp.Rows[0]["Status"]) == 1)
                {
                    bool Issend = bl.SendEmail("Shine Forgot Password OTP", "Hii "+ UserName + ", OTP for forgot password is <b>" + otp + "</b>. It is valid for 10 minutes.", Email);
                    if (Issend)
                    {
                        // Non-empty list = "OTP sent" for the page; LPin stays empty on purpose.
                        list.Add(new Users { LPin = "" });
                    }
                }
                else if (dtOtp.Rows.Count > 0 && Convert.ToInt32(dtOtp.Rows[0]["Status"]) == -1)
                {

                }
                    return Ok(list);
            }
            catch (Exception ex)
            {
                bl.BL_WriteErrorMsginLog("Login", "forgotpassword/validate", ex.Message);
            }
            return Ok();
        }
        /// <summary>6-digit OTP from a cryptographic random generator (System.Random is predictable).</summary>
        private static string NewOtp()
        {
            byte[] b = new byte[4];
            using (var rng = RandomNumberGenerator.Create())
                rng.GetBytes(b);
            return (100000 + (BitConverter.ToUInt32(b, 0) % 900000)).ToString();
        }

        [HttpGet]
        [Route("api/forgotpassword/verifyotp")]
        public IHttpActionResult VerifyFGOtp(string UserName, string Email, string OTP)
        {
            var fail = new List<SaveMessage> { new SaveMessage { MsgID = "1", Message = "OTP Mismatched" } };
            try
            {
                if (string.IsNullOrWhiteSpace(UserName) || string.IsNullOrWhiteSpace(Email) || string.IsNullOrWhiteSpace(OTP))
                    return Ok(fail);
                DataTable dt = bl.BL_ExecuteParamSP("uspPasswordResetOtp", 2, UserName, Email);
                if (dt.Rows.Count == 0)
                    return Ok(new List<SaveMessage> { new SaveMessage { MsgID = "1", Message = "OTP expired. Please request a new OTP." } });
                object otpId = dt.Rows[0]["OtpID"];
                bool unused;
                if (!PasswordHasher.Verify(OTP.Trim(), dt.Rows[0]["OtpHash"].ToString(), out unused))
                {
                    bl.BL_ExecuteParamSP("uspPasswordResetOtp", 3, null, null, null, otpId);   // counts the wrong attempt
                    return Ok(fail);
                }
                DataTable ok = bl.BL_ExecuteParamSP("uspPasswordResetOtp", 4, null, null, null, otpId);
                if (ok.Rows.Count > 0 && Convert.ToInt32(ok.Rows[0][0]) == 1)
                    return Ok(new List<SaveMessage> { new SaveMessage { MsgID = "0", Message = "OTP verified" } });
                return Ok(fail);
            }
            catch (Exception ex)
            {
                bl.BL_WriteErrorMsginLog("Login", "forgotpassword/verifyotp", ex.Message);
            }
            return Ok(fail);
        }

        public class ForgotPasswordRequest
        {
            public string UserName { get; set; }
            public string Email { get; set; }
            public string Password { get; set; }
        }

        // POST so the new password is not written to URLs / IIS logs. uspManageUsers mode 9 only
        // changes the password after forgotpassword/verifyotp succeeded (checked in the database).
        [HttpPost]
        [Route("api/forgotpassword/setpassword")]
        public IHttpActionResult GetFGsetpwd(ForgotPasswordRequest req)
        {
            try
            {
                if (req == null || string.IsNullOrEmpty(req.Password))
                    return Ok(new List<SaveMessage> { new SaveMessage { MsgID = "1", Message = "Password should not be empty" } });
                DataTable DDT = bl.BL_ExecuteParamSP("uspManageUsers", 9, 0, req.UserName, PasswordHasher.Hash(req.Password),
                    null, req.Email);
                bool updated = DDT.Rows.Count > 0 && DDT.Columns.Contains("Updated") && Convert.ToInt32(DDT.Rows[0]["Updated"]) == 1;
                List<SaveMessage> list = new List<SaveMessage>();
                list.Add(updated
                    ? new SaveMessage { MsgID = "0", Message = "Password chaged successfully" }
                    : new SaveMessage { MsgID = "1", Message = "OTP verification expired. Please request a new OTP." });
                return Ok(list);
            }
            catch (Exception ex)
            {
                bl.BL_WriteErrorMsginLog("Login", "forgotpassword/setpassword", ex.Message);
            }
            return Ok();
        }

        [HttpGet]
        [Route("api/todayroute/getpost")]
        public IHttpActionResult GetSettodayroute(string Mode, string UserID, string BeatID = "0", 
            string SalesmanID = "0", string BranchID = "0", string ProfileID = "0", string UPIID = "")
        {
            try
            {
                if (Mode == "1")
                {
                    List<CustomerVendorModel> list = new List<CustomerVendorModel>();
                    DataTable DDT = bl.BL_ExecuteParamSP("uspWebShineTodayRoute", Mode);
                    if (DDT.Rows.Count > 0)
                    {
                        for (int i = 0; i < DDT.Rows.Count; i++)
                        {
                            list.Add(new CustomerVendorModel
                            {
                                FType = DDT.Rows[i][0].ToString(),
                                Form = DDT.Rows[i][1].ToString(),
                                ID = DDT.Rows[i][2].ToString(),
                                Name = DDT.Rows[i][3].ToString(),
                            });
                        }
                    }
                    return Ok(list);
                }
                else if (Mode == "2")
                {
                    DataTable DDT = bl.BL_ExecuteParamSP("uspWebShineTodayRoute", Mode, UserID);
                    List<Users> list = new List<Users>();
                    if (DDT.Rows.Count > 0)
                    {
                        list.Add(new Users
                        {                            
                            BeatID = DDT.Rows[0]["BeatID"].ToString(),
                            SalesmanID = DDT.Rows[0]["SalesmanID"].ToString(),
                            BranchID = DDT.Rows[0]["BranchID"].ToString(),
                            PrintProfileID = DDT.Rows[0]["PrintProfileID"].ToString(),
                            UPIID = DDT.Rows[0]["UPIID"].ToString(),
                        });
                    }
                    return Ok(list);
                }
                else if (Mode == "3")
                {
                    DataTable DDT = bl.BL_ExecuteParamSP("uspWebShineTodayRoute", Mode, UserID, BeatID, 
                        SalesmanID, BranchID, ProfileID,UPIID);
                    List<SaveMessage> list = new List<SaveMessage>();
                    //if (DDT.Rows.Count > 0)
                    {
                        list.Add(new SaveMessage
                        {
                            MsgID = "0",
                            Message = "Saved successfully"
                        });
                    }
                    return Ok(list);
                }
            }
            catch (Exception ex)
            {
                bl.BL_WriteErrorMsginLog("Login", "todayroute/getpost", ex.Message);
            }
            return Ok();
        }
        [HttpGet]
        [Route("api/companyregistration")]
        public IHttpActionResult companyregistrationData()
        {
            string errr = "";
            try
            {
                DataTable dt = bl.BL_ExecuteSqlQuery("select * from tblCompanyRegistration");
                string dtjson = JsonConvert.SerializeObject(dt);
                return Ok(dtjson);
            }
            catch (Exception ex)
            {
                errr = ex.Message;
                bl.BL_WriteErrorMsginLog("Login", "companyregistration", ex.Message);
            }
            return Ok("Data not fetched. Error : " + errr);
        }
        [HttpGet]
        [Route("api/activateaccount")]
        public IHttpActionResult AccountActivation(string UID)
        {
            try
            {
                DataTable dtRes = bl.BL_ExecuteParamSP("uspManageUsers", 5, UID);
                string dtjson = JsonConvert.SerializeObject(dtRes);
                return Ok(dtjson);
            }
            catch (Exception ex)
            {
                bl.BL_WriteErrorMsginLog("Login", "activateaccount", ex.Message);
            }
            return Ok();
        }
        //[CookieAuthorize]
        [HttpGet]
        [Route("api/validatepermissions")]
        public IHttpActionResult validatepermissionsData(string UID)
        {
            try
            {
                DataSet ds = new DataSet();
                DataTable dt = bl.BL_ExecuteSqlQuery("select * from tblCompanyRegistration");
                dt.TableName = "CompanyReg";
                ds.Tables.Add(dt);
                DataTable dtAppconfig = bl.BL_ExecuteParamSP("uspManageApplicationConfig", 1);
                dtAppconfig.TableName = "AppConfig";
                ds.Tables.Add(dtAppconfig);
                int ThemeID = bl.BL_nValidation(dtAppconfig.Rows[0]["ThemeID"].ToString());

                DataTable dtRes = bl.BL_ExecuteParamSP("uspManageUsers", 4, UID);
                dtRes.TableName = "UserData";
                ds.Tables.Add(dtRes);
                string RID = dtRes.Rows[0]["RoleID"].ToString();
                DataTable dtParent = bl.BL_ExecuteParamSP("uspMenuPermission", 1, null);
                dtParent.TableName = "ParentMenu";
                ds.Tables.Add(dtParent);
                DataTable dtPermission = bl.BL_ExecuteParamSP("uspMenuPermission", 2, RID, UID);
                dtPermission.TableName = "UserMenus";
                ds.Tables.Add(dtPermission);
                DataTable dtReportParent = bl.BL_ExecuteParamSP("uspReportPermission", 1, RID);
                dtReportParent.TableName = "ParentRepMenu";
                ds.Tables.Add(dtReportParent);
                DataTable dtReportPermission = bl.BL_ExecuteParamSP("uspReportPermission", 2, RID, UID);
                dtReportPermission.TableName = "UserRepMenus";
                ds.Tables.Add(dtReportPermission);

                DataTable dtFinReportParent = bl.BL_ExecuteParamSP("uspFinancialReportPermission", 1, RID);
                dtFinReportParent.TableName = "ParentFinRepMenu";
                ds.Tables.Add(dtFinReportParent);
                DataTable dtFinReportPermission = bl.BL_ExecuteParamSP("uspFinancialReportPermission", 2, RID, UID);
                dtFinReportPermission.TableName = "UserFinRepMenus";
                ds.Tables.Add(dtFinReportPermission);
                DataTable DDT = bl.BL_ExecuteParamSP("uspManageColorSettings", 1, ThemeID);
                dtFinReportPermission.TableName = "ThemeData";
                ds.Tables.Add(DDT);
                string dtjson = JsonConvert.SerializeObject(ds);
                return Ok(dtjson);
            }
            catch (Exception ex)
            {
                bl.BL_WriteErrorMsginLog("Login", "validatepermissions", ex.Message);
            }
            return Ok();
        }
        [CookieAuthorize]
        [HttpGet]
        [Route("api/loginhistory/users")]
        public IHttpActionResult Getloghistoryusers()
        {
            try
            {
                DataTable dtRes = bl.BL_ExecuteParamSP("uspLoginHistroy", 1);
                return Ok(dtRes);
            }
            catch (Exception ex)
            {
                bl.BL_WriteErrorMsginLog("Login", "loginhistory/users", ex.Message);
            }
            return Ok();
        }
        [CookieAuthorize]
        [HttpGet]
        [Route("api/loginhistory/userdata")]
        public IHttpActionResult Getloghistoryuserdata(string UserID,string FromDate,string ToDate)
        {
            try
            {
                DataTable dtRes = bl.BL_ExecuteParamSP("uspLoginHistroy", 2, UserID, FromDate, ToDate);
                return Ok(dtRes);
            }
            catch (Exception ex)
            {
                bl.BL_WriteErrorMsginLog("Login", "loginhistory/userdata", ex.Message);
            }
            return Ok();
        }
    }
    /// <summary>
    /// This is the Class which will call to the web service and generate wsdl and implement
    /// </summary>
    public class WSProxy
    {
        /// <summary>
        /// 
        /// </summary>
        /// <param name="webServiceAsmxUrl">Web service url - EX : http://localhost:49931/Service1.asmx </param>
        /// <param name="serviceName">Web service class name - EX : Service1 </param>
        /// <param name="methodName">Web service method name - EX : "AddNumbers" webmethod or "HelloWorld" webmethod available inside "Service1" service class</param>
        /// <param name="args">the arguments/parameters to be passed for the web service method - in case of "HelloWorld" webmethod, no parameters 
        ///                    and in case of "AddNumbers" webmethod, two parameters</param>
        /// <returns>the result returnd from the web service method</returns>
        [SecurityPermissionAttribute(SecurityAction.Demand, Unrestricted = true)]
        public static object CallWebService(string webServiceAsmxUrl, string serviceName, string methodName, object[] args)
        {
            System.Net.WebClient client = new System.Net.WebClient();

            // Connect To the web service
            System.IO.Stream stream = client.OpenRead(webServiceAsmxUrl + "?wsdl");

            // Now read the WSDL file describing a service.
            ServiceDescription description = ServiceDescription.Read(stream);

            ///// LOAD THE DOM /////////

            // Initialize a service description importer.

            ServiceDescriptionImporter importer = new ServiceDescriptionImporter();
            importer.ProtocolName = "Soap12"; // Use SOAP 1.2.
            importer.AddServiceDescription(description, null, null);

            // Generate a proxy client.
            importer.Style = ServiceDescriptionImportStyle.Client;

            // Generate properties to represent primitive values.
            importer.CodeGenerationOptions = System.Xml.Serialization.CodeGenerationOptions.GenerateProperties;

            // Initialize a Code-DOM tree into which we will import the service.
            CodeNamespace nmspace = new CodeNamespace();
            CodeCompileUnit unit1 = new CodeCompileUnit();
            unit1.Namespaces.Add(nmspace);

            // Import the service into the Code-DOM tree. This creates proxy code that uses the service.
            ServiceDescriptionImportWarnings warning = importer.Import(nmspace, unit1);

            if (warning == 0) // If zero then we are good to go
            {

                // Generate the proxy code
                CodeDomProvider provider1 = CodeDomProvider.CreateProvider("CSharp");

                // Compile the assembly proxy with the appropriate references
                string[] assemblyReferences = new string[5] { "System.dll", "System.Web.Services.dll", "System.Web.dll", "System.Xml.dll", "System.Data.dll" };

                CompilerParameters parms = new CompilerParameters(assemblyReferences);

                CompilerResults results = provider1.CompileAssemblyFromDom(parms, unit1);

                // Check For Errors
                if (results.Errors.Count > 0)
                {
                    foreach (CompilerError oops in results.Errors)
                    {
                        System.Diagnostics.Debug.WriteLine("========Compiler error============");
                        System.Diagnostics.Debug.WriteLine(oops.ErrorText);
                    }
                    throw new System.Exception("Compile Error Occured calling webservice. Check Debug ouput window.");
                }

                // Finally, Invoke the web service method

                object wsvcClass = results.CompiledAssembly.CreateInstance(serviceName);

                MethodInfo mi = wsvcClass.GetType().GetMethod(methodName);
                object Result = null;
                try
                {
                    object[] objArray = args;
                    return mi.Invoke(wsvcClass, objArray);//
                }
                catch (TargetInvocationException ex)
                {
                    MessageBox.Show(ex.InnerException.Message);
                }
                return Result;
            }

            else
            {
                return null;
            }
        }
    }
}