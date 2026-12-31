using ClosedXML.Excel;
using DocumentFormat.OpenXml.Bibliography;
using DocumentFormat.OpenXml.Drawing;
using DocumentFormat.OpenXml.Vml;
using DocumentFormat.OpenXml.Wordprocessing;
using Newtonsoft.Json;
using SampWebApi.BuisnessLayer;
using SampWebApi.Models;
using SampWebApi.Utility;
using SixLabors.ImageSharp;
using System;
using System.Collections.Generic;
using System.Data;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Mail;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Web.Http;
using System.Web.Http.Cors;
using System.Web.Http.Results;
using System.Web.UI.WebControls;
using System.Windows.Forms;
using System.Windows.Interop;
using System.Xml.Linq;
using WebGrease.Activities;
using static System.Net.WebRequestMethods;

namespace SampWebApi.Controllers
{
    [CookieAuthorize]
    public class ReportController : ApiController
    {
        public string strExtension = ".xlsx";
        public string strFileName = "";
        public string strSheetName { get; set; }
        public string strFilePath
        {
            get; set;
        }
        clsBusinessLayer bl = new clsBusinessLayer();
        [HttpGet]
        [Route("api/Reportpermissions")]
        public IHttpActionResult GetPermissionsReports(string UID)
        {
            try
            {
                DataSet ds = new DataSet();
                DataTable dtRes = bl.BL_ExecuteParamSP("uspManageUsers", 4, UID);
                string RID = dtRes.Rows[0]["RoleID"].ToString();
                DataTable dtReportParent = bl.BL_ExecuteParamSP("uspReportPermission", 1, RID);
                dtReportParent.TableName = "ParentRepMenu";
                ds.Tables.Add(dtReportParent);
                DataTable dtReportPermission = bl.BL_ExecuteParamSP("uspReportPermission", 2, RID, UID);
                dtReportPermission.TableName = "UserRepMenus";
                ds.Tables.Add(dtReportPermission);
                string dtjson = JsonConvert.SerializeObject(ds);
                return Ok(dtjson);
            }
            catch(Exception ex)
            {
                bl.BL_WriteErrorMsginLog("Report", "Reportpermissions", ex.Message);
            }
            return Ok();
        }


            [HttpGet]
        [Route("api/reportparameters/get")]
        public IHttpActionResult GetData(string Mode, string ReportID, string ALName = null)
        {
            try
            {
                DataTable DDT = new DataTable();
                if (Mode == "0")
                {
                    DDT = bl.BL_ExecuteParamSP("uspManageReports", Mode, ReportID);
                    string JSONCONV = JsonConvert.SerializeObject(DDT);
                    return Ok(JSONCONV);
                }
                if (Mode == "1")
                {
                    DDT = bl.BL_ExecuteParamSP("uspManageReports", Mode, ReportID);
                    List<ReportParameters> list = new List<ReportParameters>();
                    for (int i = 0; i < DDT.Rows.Count; i++)
                    {
                        list.Add(new ReportParameters
                        {
                            ParameterID = DDT.Rows[i]["ParameterID"].ToString(),
                            ReportID = DDT.Rows[i]["ReportID"].ToString(),
                            ParameterName = DDT.Rows[i]["ParameterName"].ToString(),
                            ParameterType = DDT.Rows[i]["ParameterType"].ToString(),
                            IsMandatory = DDT.Rows[i]["IsMandatory"].ToString(),
                            ParamOrder = DDT.Rows[i]["ParamOrder"].ToString(),
                            AutolistName = DDT.Rows[i]["AutolistName"].ToString()
                        });
                    }
                    return Ok(list);
                }
                else if (Mode == "2")
                {
                    List<SingleMasterModel> list = new List<SingleMasterModel>();
                    DDT = bl.BL_ExecuteParamSP("uspManageReports", Mode, ReportID, ALName);
                    for (int i = 0; i < DDT.Rows.Count; i++)
                    {
                        list.Add(new SingleMasterModel
                        {
                            ID = DDT.Rows[i]["ID"].ToString(),
                            Name = DDT.Rows[i]["Name"].ToString(),
                        });
                    }
                    return Ok(list);
                }
            }
            catch(Exception ex)
            {
                bl.BL_WriteErrorMsginLog("Report", "reportparameters/get", ex.Message);
            }
            return Ok();
        }
        [HttpPost]
        [Route("api/reportgenerate/get")]
        public IHttpActionResult GeerateData(ReportParameters listParams)
        {
            try
            {
                DataTable DDT = new DataTable();
                if (listParams != null)
                {
                    object[] objParamValue = new object[listParams.lstvFilters.Count];
                    for (int i = 0; i < objParamValue.Length; i++)
                    {
                        objParamValue[i] = !string.IsNullOrEmpty(listParams.lstvFilters[i].Param1) ? listParams.lstvFilters[i].Param1 : null;
                    }
                    DDT = bl.BL_ExecuteParamSP(listParams.ProcedureName, objParamValue);//, listParams.Param2, listParams.Param3, listParams.Param4
                    if (DDT.Rows.Count > 0)
                    {
                        string JSONCONV = JsonConvert.SerializeObject(DDT);
                        return Ok(JSONCONV);
                    }
                    else
                    {
                        return Ok();
                    }
                }

                else
                {
                    return Ok();
                }
            }
            catch (Exception ex)
            {
                bl.BL_WriteErrorMsginLog("Report", "reportgenerate/get", ex.Message);
            }
            return Ok();
        }

            public void ExportToExcel(DataTable DtData)
        {
            try
            {
                //ReportExport\
                string FPt = AppDomain.CurrentDomain.BaseDirectory;
                strFilePath = FPt + "ReportExport\\";
                
                //Exporting to Excel
                if (!Directory.Exists(strFilePath))
                {
                    Directory.CreateDirectory(strFilePath);
                }
                using (XLWorkbook wb = new XLWorkbook())
                {
                    Int32 len = strSheetName.Length;
                    wb.Worksheets.Add(DtData, strSheetName.Substring(0, len).Trim());
                    wb.SaveAs(strFilePath + strFileName + strExtension);
                }
            }
            catch (IOException)
            {

            }
            catch (Exception)
            {
                throw;
            }
        }
        public void ExportToExcelbyDataSet(DataSet DtData)
        {
            try
            {
                //ReportExport\
                string FPt = AppDomain.CurrentDomain.BaseDirectory;
                strFilePath = FPt + "ReportExport\\";

                //Exporting to Excel
                if (!Directory.Exists(strFilePath))
                {
                    Directory.CreateDirectory(strFilePath);
                }
                using (XLWorkbook wb = new XLWorkbook())
                {
                    Int32 len = strSheetName.Length;
                    wb.Worksheets.Add(DtData);
                    wb.SaveAs(strFilePath + strFileName + strExtension);
                }
            }
            catch (IOException)
            {

            }
            catch (Exception)
            {
                throw;
            }
        }
        [HttpPost]
        [Route("api/reportexport/export")]
        public IHttpActionResult ExportData(ReportParameters listParams)
        {
            try
            {
                DataTable DDT = new DataTable();
                HttpResponseMessage response = new HttpResponseMessage(HttpStatusCode.OK)
                {
                    //Content = new ByteArrayContent(fileBytes)
                };
                if (listParams != null)
                {
                    object[] objParamValue = new object[listParams.lstvFilters.Count];
                    for (int i = 0; i < objParamValue.Length; i++)
                    {
                        objParamValue[i] = !string.IsNullOrEmpty(listParams.lstvFilters[i].Param1) ? listParams.lstvFilters[i].Param1 : null;
                    }
                    DDT = bl.BL_ExecuteParamSP(listParams.ProcedureName, objParamValue);//, listParams.Param2, listParams.Param3, listParams.Param4
                    if (DDT.Rows.Count > 0)
                    {
                        strSheetName = "Data";
                        strFileName = "Report_" + DateTime.Now.ToString("yyyyMMddHHmmss");
                        //string JSONCONV = JsonConvert.SerializeObject(DDT);
                        ExportToExcel(DDT);
                        var sDocument = strFilePath + strFileName + strExtension;
                        byte[] fileBytes = System.IO.File.ReadAllBytes(sDocument);
                        string fileName = strFileName + strExtension;

                        return Ok(fileName);
                    }
                    else
                    {
                        return Ok();
                    }
                }
                else
                {
                    return Ok();
                }
            }
            catch (Exception ex)
            {
                bl.BL_WriteErrorMsginLog("Report", "reportexport/export", ex.Message);
            }
            return Ok();
        }

        [HttpGet]
        [Route("api/gstreportexport/gstexport")]
        public HttpResponseMessage GSTExportData(string FromDate,string ToDate,string EInvOnly,string Branch)
        {
            try
            {
                DataSet dtGSTData = new DataSet();

                DataTable DDT = new DataTable();
                DataSet DS = new DataSet();
                DataTable dtdata = bl.BL_ExecuteParamSP("uspGetFullGSTInfoReport", "S", FromDate, ToDate, EInvOnly, Branch);
                if (dtdata.Rows.Count > 0)
                {
                    DS.Tables.Add(dtdata); DS.Tables[DS.Tables.Count - 1].TableName = "Sales";
                }

                dtdata = bl.BL_ExecuteParamSP("uspGetFullGSTInfoReport", "SR", FromDate, ToDate, EInvOnly, Branch);
                if (dtdata.Rows.Count > 0)
                {
                    DS.Tables.Add(dtdata); DS.Tables[DS.Tables.Count - 1].TableName = "Sales Return";
                }

                dtdata = bl.BL_ExecuteParamSP("uspGetFullGSTInfoReport", "P", FromDate, ToDate, EInvOnly, Branch);
                if (dtdata.Rows.Count > 0)
                {
                    DS.Tables.Add(dtdata); DS.Tables[DS.Tables.Count - 1].TableName = "Purchase";
                }
                dtdata = bl.BL_ExecuteParamSP("uspGetFullGSTInfoReport", "PR", FromDate, ToDate, EInvOnly, Branch);
                if (dtdata.Rows.Count > 0)
                {
                    DS.Tables.Add(dtdata); DS.Tables[DS.Tables.Count - 1].TableName = "Purchase Return";
                }
                dtdata = bl.BL_ExecuteParamSP("uspGetFullGSTInfoReport", "PV", FromDate, ToDate, EInvOnly, Branch);
                if (dtdata.Rows.Count > 0)
                {
                    DS.Tables.Add(dtdata); DS.Tables[DS.Tables.Count - 1].TableName = "Payable Voucher";
                }
                dtdata = bl.BL_ExecuteParamSP("uspGetFullGSTInfoReport", "RV", FromDate, ToDate, EInvOnly, Branch);
                if (dtdata.Rows.Count > 0)
                {
                    DS.Tables.Add(dtdata); DS.Tables[DS.Tables.Count - 1].TableName = "Recievable Vouncer";
                }

                dtdata = bl.BL_ExecuteParamSP("uspLatestGSTReportInfo", "b2b", FromDate, ToDate, EInvOnly, Branch);
                if (dtdata.Rows.Count > 0)
                {
                    DS.Tables.Add(dtdata); DS.Tables[DS.Tables.Count - 1].TableName = "b2b";
                }
                dtdata = bl.BL_ExecuteParamSP("uspLatestGSTReportInfo", "b2cl", FromDate, ToDate, EInvOnly, Branch);
                if (dtdata.Rows.Count > 0)
                {
                    DS.Tables.Add(dtdata); DS.Tables[DS.Tables.Count - 1].TableName = "b2cl";
                }
                dtdata = bl.BL_ExecuteParamSP("uspLatestGSTReportInfo", "b2cs", FromDate, ToDate, EInvOnly, Branch);
                if (dtdata.Rows.Count > 0)
                {
                    DS.Tables.Add(dtdata); DS.Tables[DS.Tables.Count - 1].TableName = "b2cs";
                }
                dtdata = bl.BL_ExecuteParamSP("uspLatestGSTReportInfo", "cdnr", FromDate, ToDate, EInvOnly, Branch);
                if (dtdata.Rows.Count > 0)
                {
                    DS.Tables.Add(dtdata); DS.Tables[DS.Tables.Count - 1].TableName = "cdnr";
                }
                dtdata = bl.BL_ExecuteParamSP("uspLatestGSTReportInfo", "cdnur", FromDate, ToDate, EInvOnly, Branch);
                if (dtdata.Rows.Count > 0)
                {
                    DS.Tables.Add(dtdata); DS.Tables[DS.Tables.Count - 1].TableName = "cdnur";
                }
                dtdata = bl.BL_ExecuteParamSP("uspLatestGSTReportInfo", "HSN", FromDate, ToDate, EInvOnly, Branch);
                if (dtdata.Rows.Count > 0)
                {
                    DS.Tables.Add(dtdata); DS.Tables[DS.Tables.Count - 1].TableName = "HSN";
                }
                dtdata = bl.BL_ExecuteParamSP("uspLatestGSTReportInfo", "HSNB2B", FromDate, ToDate, EInvOnly, Branch);
                if (dtdata.Rows.Count > 0)
                {
                    DS.Tables.Add(dtdata); DS.Tables[DS.Tables.Count - 1].TableName = "hsn(b2b)";
                }
                dtdata = bl.BL_ExecuteParamSP("uspLatestGSTReportInfo", "HSNB2C", FromDate, ToDate, EInvOnly, Branch);
                if (dtdata.Rows.Count > 0)
                {
                    DS.Tables.Add(dtdata); DS.Tables[DS.Tables.Count - 1].TableName = "hsn(b2c)";
                }
                //dtdata = bl.BL_ExecuteParamSP("uspLatestGSTReportInfo", "Extempted", FromDate,ToDate, EInvOnly);
                //DS.Tables.Add(dtdata); DS.Tables[14].TableName = "Extempted";

                dtdata = bl.BL_ExecuteParamSP("uspLatestGSTReportInfo", "Documents", FromDate, ToDate, EInvOnly, Branch);
                if (dtdata.Rows.Count > 0)
                {
                    DS.Tables.Add(dtdata); DS.Tables[DS.Tables.Count - 1].TableName = "Documents";
                }

                strSheetName = "Data";
                strFileName = "GST_Report_" + DateTime.Now.ToString("yyyyMMddHHmmss");
                //string JSONCONV = JsonConvert.SerializeObject(DDT);
                ExportToExcelbyDataSet(DS);
                var sDocument = strFilePath + strFileName + strExtension;
                byte[] fileBytes = System.IO.File.ReadAllBytes(sDocument);
                string fileName = strFileName + strExtension;
                //return File(fileBytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", fileName);
                if (!System.IO.File.Exists(strFilePath + strFileName + strExtension))
                    return new HttpResponseMessage(HttpStatusCode.NotFound);

                var result = new HttpResponseMessage(HttpStatusCode.OK);
                var stream = new FileStream(strFilePath + strFileName + strExtension, FileMode.Open, FileAccess.Read);
                result.Content = new StreamContent(stream);
                result.Content.Headers.ContentType = new MediaTypeHeaderValue("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet");
                result.Content.Headers.ContentDisposition = new ContentDispositionHeaderValue("attachment")
                {
                    FileName = fileName
                };
                return result;
            }
            catch(Exception ex)
            {
                bl.BL_WriteErrorMsginLog("Report", "gstreportexport/gstexport", ex.Message);
            }
            return new HttpResponseMessage(HttpStatusCode.OK);
                        
        }
        [HttpGet]
        [Route("api/reportscript/get")]
        public HttpResponseMessage GetreportscriptData(string ReportID, string ReportName)
        {
            try
            {
                string strAppStartPath = System.Configuration.ConfigurationManager.AppSettings["SupportFilePath"] + "\\Report_Script_Data\\";
                if (!Directory.Exists(strAppStartPath))
                {
                    Directory.CreateDirectory(strAppStartPath);
                }
                string strFileName = ReportName + "_" + DateTime.Now.ToString("yyyymmddhhmmss") + ".txt";
                using (StreamWriter sw = System.IO.File.CreateText(System.IO.Path.Combine(strAppStartPath, strFileName)))
                {
                    DataTable dt = new DataTable();
                    for (int nCount = 1; nCount <= 10; nCount++)
                    {
                        dt = bl.BL_ExecuteParamSP("uspReportScript", nCount, ReportID);
                        if (dt.Rows.Count > 0)
                        {
                            for (int iRow = 0; iRow < dt.Rows.Count; iRow++)
                            {
                                if (nCount == 8)
                                {
                                    string strQuery = dt.Rows[iRow][0].ToString(), strColumnQuery = "";
                                    for (int iCol = 1; iCol < dt.Columns.Count; iCol++)
                                    {
                                        strColumnQuery = strColumnQuery + (string.IsNullOrEmpty(Convert.ToString(dt.Rows[iRow][iCol])) ? (iCol == dt.Columns.Count - 1 ? "NULL" : "NULL,")
                                            : "'" + Convert.ToString(dt.Rows[iRow][iCol]) + (iCol == dt.Columns.Count - 1 ? "'" : "',"));
                                    }
                                    strQuery = strQuery + strColumnQuery + ")";
                                    sw.WriteLine(strQuery);
                                    if (iRow == (dt.Rows.Count - 1))
                                    {
                                        sw.WriteLine("GO");
                                    }
                                }
                                else
                                {
                                    if (!string.IsNullOrEmpty(Convert.ToString(dt.Rows[iRow][0]).Trim()))
                                        sw.WriteLine(Convert.ToString(dt.Rows[iRow][0]).Trim());
                                }
                            }
                            sw.WriteLine("");
                        }

                    }
                }
                Type officeType = Type.GetTypeFromProgID("Excel.Application");
                var sDocument = System.IO.Path.Combine(strAppStartPath, strFileName);
                byte[] fileBytes = System.IO.File.ReadAllBytes(sDocument);
                //return File(fileBytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", fileName);
                if (!System.IO.File.Exists(System.IO.Path.Combine(strAppStartPath, strFileName)))
                    return new HttpResponseMessage(HttpStatusCode.NotFound);

                var result = new HttpResponseMessage(HttpStatusCode.OK);
                var stream = new FileStream(System.IO.Path.Combine(strAppStartPath, strFileName), FileMode.Open, FileAccess.Read);
                result.Content = new StreamContent(stream);
                result.Content.Headers.ContentType = new MediaTypeHeaderValue("text/plain");
                result.Content.Headers.ContentDisposition = new ContentDispositionHeaderValue("attachment")
                {
                    FileName = strFileName
                };
                return result;
            }
            catch(Exception ex)
            {
                bl.BL_WriteErrorMsginLog("Report", "reportscript/get", ex.Message);
            }
            return new HttpResponseMessage(HttpStatusCode.OK);
        }
        [HttpGet]
        [Route("api/columnsettingssript")]
        public HttpResponseMessage Getcolumnsettingssript(string FormType, string FormID)
        {
            try
            {
                string strAppStartPath = System.Configuration.ConfigurationManager.AppSettings["SupportFilePath"] + "\\Report_Script_Data\\";
                if (!Directory.Exists(strAppStartPath))
                {
                    Directory.CreateDirectory(strAppStartPath);
                }
                DataSet dtColsett = bl.BL_ExecuteParamSPDataset("uspColumnsettingsscript", FormType, FormID);
                string ReportName = !string.IsNullOrEmpty(dtColsett.Tables[0].Rows[0][0].ToString()) ? dtColsett.Tables[0].Rows[0][0].ToString() : "Columnscript";
                DataTable dt = dtColsett.Tables[1];
                string strFileName = ReportName + "_" + DateTime.Now.ToString("yyyymmddhhmmss") + ".txt";
                using (StreamWriter sw = System.IO.File.CreateText(System.IO.Path.Combine(strAppStartPath, strFileName)))
                {                    
                        if (dt.Rows.Count > 0)
                        {
                            for (int iRow = 0; iRow < dt.Rows.Count; iRow++)
                            {
                                if (!string.IsNullOrEmpty(Convert.ToString(dt.Rows[iRow][0]).Trim()))
                                        sw.WriteLine(Convert.ToString(dt.Rows[iRow][0]).Trim());
                            }
                            sw.WriteLine("");
                        }

                    
                }
                Type officeType = Type.GetTypeFromProgID("Excel.Application");
                var sDocument = System.IO.Path.Combine(strAppStartPath, strFileName);
                byte[] fileBytes = System.IO.File.ReadAllBytes(sDocument);
                //return File(fileBytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", fileName);
                if (!System.IO.File.Exists(System.IO.Path.Combine(strAppStartPath, strFileName)))
                    return new HttpResponseMessage(HttpStatusCode.NotFound);

                var result = new HttpResponseMessage(HttpStatusCode.OK);
                var stream = new FileStream(System.IO.Path.Combine(strAppStartPath, strFileName), FileMode.Open, FileAccess.Read);
                result.Content = new StreamContent(stream);
                result.Content.Headers.ContentType = new MediaTypeHeaderValue("text/plain");
                result.Content.Headers.ContentDisposition = new ContentDispositionHeaderValue("attachment")
                {
                    FileName = strFileName
                };
                return result;
            }
            catch (Exception ex)
            {
                bl.BL_WriteErrorMsginLog("Report", "reportscript/get", ex.Message);
            }
            return new HttpResponseMessage(HttpStatusCode.OK);
        }
        [HttpGet]
        [Route("api/reportcolumnsettings/getRepColumnSettings")]
        public IHttpActionResult GetColumnData(string Mode,string ReportID,string TableID)
        {
            try
            {
                if (Mode == "1")
                {
                    DataTable dtResult = bl.BL_ExecuteParamSP("uspGetSetReportColumnSettings", Mode, ReportID, TableID);
                    string JSONCONV = JsonConvert.SerializeObject(dtResult);
                    return Ok(JSONCONV);
                }
                if (Mode == "2")
                {
                    List<ReportColumnDataModel> list = new List<ReportColumnDataModel>();
                    DataTable dtResult = bl.BL_ExecuteParamSP("uspGetSetReportColumnSettings", Mode, ReportID, TableID);
                    for (int i = 0; i < dtResult.Rows.Count; i++)
                    {
                        //ReportID	TableID	ColumnID	ColumnName	DisplayColumnName	Width	Visible	Alignment	DisplayIndex	IsHiddenColumn                    
                        list.Add(new ReportColumnDataModel()
                        {
                            field = dtResult.Rows[i]["ColumnName"].ToString(),
                            headerText = dtResult.Rows[i]["DisplayColumnName"].ToString(),
                            visible = dtResult.Rows[i]["Visible"].ToString() == "1" ? true : false,
                            width = dtResult.Rows[i]["Width"].ToString(),
                            showInColumnChooser = dtResult.Rows[i]["IsHiddenColumn"].ToString() == "1" ? false : true,
                            textAlign = dtResult.Rows[i]["Alignment"].ToString() == "1" ? "left" : dtResult.Rows[i]["Alignment"].ToString() == "2" ? "right" : "center",
                            Total = dtResult.Rows[i]["Total"].ToString(),
                            TotalYN = dtResult.Rows[i]["TotalYN"].ToString(),
                        });
                    }
                    return Ok(list);
                }
            }
            catch(Exception ex)
            {
                bl.BL_WriteErrorMsginLog("Report", "reportcolumnsettings/getRepColumnSettings", ex.Message);
            }
            return Ok();
        }
        [HttpPost]
        [Route("api/reportcolumnsettings/SaveRepColumnSettings")]
        public IHttpActionResult GetColumnData(List<ReportModel> ColumnSettingData)
        {
            try
            {
                if (ColumnSettingData != null)
                {
                    List<SaveMessage> list = new List<SaveMessage>();
                    foreach (ReportModel item in ColumnSettingData)
                    {
                        bl.BL_ExecuteParamSP("uspSaveReportColumnSettings", item.ReportID, item.TableID, item.ColumnID, item.ColumnName,
                          item.DisplayColumnName, item.Width, item.Visible, item.Alignment, item.DisplayIndex, item.TotalYN);
                    }
                    list.Add(new SaveMessage()
                    {
                        MsgID = "0",
                        Message = "Saved Successfully"
                    });
                    return Ok(list);
                }
            }
            catch(Exception ex)
            {
                bl.BL_WriteErrorMsginLog("Report", "reportcolumnsettings/SaveRepColumnSettings", ex.Message);
            }
            return Ok();
        }
        [HttpPost]
        [Route("api/commonfilter/commonfilterdata")]
        public IHttpActionResult commonfilterdata([FromBody] CommonDocsFilter FilterData)
        {
            try
            {
                DataTable DDT = new DataTable();
                HttpResponseMessage response = new HttpResponseMessage(HttpStatusCode.OK)
                {
                    //Content = new ByteArrayContent(fileBytes)
                };
                if (FilterData != null)
                {
                    string DocValue = "";
                    if (!string.IsNullOrEmpty(FilterData.DocRange))
                    {
                        DataTable dtRanges = bl.BL_StringSplitCommaHyphen(FilterData.DocRange);

                        for (int i = 0; i < dtRanges.Rows.Count; i++)
                        {
                            DocValue += FilterData.TransName.ToLower() == "delivery" ? (dtRanges.Rows[i][0].ToString() + ",") : ("'" + dtRanges.Rows[i][0].ToString() + "',");
                        }
                    }
                    DataTable dtResult = new DataTable();
                    if (FilterData.TransName.ToLower() == "delivery")
                    {
                        dtResult = bl.BL_ExecuteParamSP("uspLoadDeliveryDocumentData", FilterData.Branch, FilterData.FromDate, FilterData.ToDate,
                            DocValue, FilterData.Party, FilterData.FilterType, FilterData.TransMode, FilterData.TransIdentID);
                    }
                    else
                    {
                        dtResult = bl.BL_ExecuteParamSP("uspCommonDocumentFilter", FilterData.Branch, FilterData.TransID, FilterData.FromDate, FilterData.ToDate,
                               DocValue, FilterData.Party, FilterData.FilterType);
                    }
                    string JSONCONV = JsonConvert.SerializeObject(dtResult);
                    return Ok(JSONCONV);
                }
            }
            catch(Exception ex)
            {
                bl.BL_WriteErrorMsginLog("Report", "commonfilter/commonfilterdata", ex.Message);
            }
            return Ok();
        }

        [HttpGet]
        [Route("api/columnsettings/getcolumnsettings")]
        public IHttpActionResult GetGendralColumnData(string Mode, string FormID, string TableID,string FormorReport)
        {
            try
            {
                if (Mode == "1")
                {
                    DataTable dtResult = bl.BL_ExecuteParamSP("uspGetGendralColumnSettings", Mode, FormID, TableID, FormorReport);
                    string JSONCONV = JsonConvert.SerializeObject(dtResult);
                    return Ok(JSONCONV);
                }
                if (Mode == "2")
                {
                    List<ColumnSettingsDataModel> list = new List<ColumnSettingsDataModel>();
                    DataTable dtResult = bl.BL_ExecuteParamSP("uspGetGendralColumnSettings", Mode, FormID, TableID, FormorReport);
                    for (int i = 0; i < dtResult.Rows.Count; i++)
                    {
                        string coltype = !string.IsNullOrEmpty(dtResult.Rows[i]["ColumnType"].ToString()) ? dtResult.Rows[i]["ColumnType"].ToString() : "1";
                        //field	header	type	width	align	visible	EnableColumnMenu	ShowinColumnOption	Total	TotalYN	EnableSum	EnableAvg	precision	ClickPopup
                        list.Add(new ColumnSettingsDataModel()
                        {
                            field = dtResult.Rows[i]["ColumnName"].ToString(),
                            header = dtResult.Rows[i]["DisplayColumnName"].ToString(),
                            type = coltype == "3" ? "labeldecimal" :coltype == "2" ? "labelnumber" : coltype == "4" ? "labeldate" : "label",
                            ColumnType = coltype,
                            width = Convert.ToInt32(dtResult.Rows[i]["Width"].ToString()),
                            align = dtResult.Rows[i]["Alignment"].ToString() == "1" ? "left" : dtResult.Rows[i]["Alignment"].ToString() == "2" ? "right" : "center",
                            visible = dtResult.Rows[i]["Visible"].ToString() == "1" ? true : false,
                            EnableColumnMenu = dtResult.Rows[i]["EnableColumnMenu"].ToString() == "1" ? true : false,
                            ShowinColumnOption = dtResult.Rows[i]["ShowinColumnOption"].ToString() == "0" ? false : true,
                            Total = dtResult.Rows[i]["Total"].ToString() == "0" ? true : false,
                            TotalYN = dtResult.Rows[i]["TotalYN"].ToString(),
                            EnableSum = dtResult.Rows[i]["EnableSum"].ToString() == "1" ? true : false,
                            EnableAvg = dtResult.Rows[i]["EnableAvg"].ToString() == "1" ? true : false,
                            EnableCount = dtResult.Rows[i]["EnableCount"].ToString() == "1" ? true : false,
                            EnableUnique = dtResult.Rows[i]["EnableUnique"].ToString() == "1" ? true : false,
                            ClickPopup = dtResult.Rows[i]["ClickPopup"].ToString() == "1" ? true : false,
                            precision = dtResult.Rows[i]["precision"].ToString(),
                            PrintYN = dtResult.Rows[i]["PrintYN"].ToString() == "1" ? true : false,
                            Printwidth = Convert.ToInt32(dtResult.Rows[i]["PrintWidth"].ToString()),
                            PrintColumnName = dtResult.Rows[i]["PrintColumnName"].ToString(),
                        });
                    }
                    return Ok(list);
                }
                if (Mode == "3")
                {
                    DataTable dtResult = bl.BL_ExecuteParamSP("uspGetGendralColumnSettings", Mode, FormID, TableID, FormorReport);
                    return Ok(dtResult);
                }
            }
            catch(Exception ex)
            {
                bl.BL_WriteErrorMsginLog("Report", "columnsettings/getcolumnsettings", ex.Message);
            }
            return Ok();
        }
        [HttpPost]
        [Route("api/columnsettings/Savecolumnsettings")]
        public IHttpActionResult saveGenColumnData(List<ColumnSettingsModel> ColumnSettingData)
        {
            try
            {
                if (ColumnSettingData != null)
                {
                    var list = new List<object>();
                    foreach (ColumnSettingsModel item in ColumnSettingData)
                    {
                        bl.BL_ExecuteParamSP("uspSaveGendralColumnSettings", 1, item.FormID, item.TableID, item.ColumnID, item.FormorReport,
                          item.DisplayColumnName, item.Width, item.Visible, item.Alignment, item.DisplayIndex, item.TotalYN, item.EnableSum,
                          item.EnableAvg, item.EnableCount, item.EnableUnique, item.EnableColumnMenu, item.ShowinColumnOption, item.PrintYN ? 1 : 0, item.PrintColumnName,
                          !string.IsNullOrEmpty(item.Printwidth.ToString()) ? item.Printwidth : 0,
                          !string.IsNullOrEmpty(item.ColumnType.ToString()) ? item.ColumnType : "1");
                    }
                    List<ColumnSettingsDataModel> Columnlist = new List<ColumnSettingsDataModel>();
                    DataTable dtResult = bl.BL_ExecuteParamSP("uspGetGendralColumnSettings", 2, ColumnSettingData[0].FormID, ColumnSettingData[0].TableID, ColumnSettingData[0].FormorReport);
                    for (int i = 0; i < dtResult.Rows.Count; i++)
                    {
                        string coltype = !string.IsNullOrEmpty(dtResult.Rows[i]["ColumnType"].ToString()) ? dtResult.Rows[i]["ColumnType"].ToString() : "1";

                        Columnlist.Add(new ColumnSettingsDataModel()
                        {
                            field = dtResult.Rows[i]["ColumnName"].ToString(),
                            header = dtResult.Rows[i]["DisplayColumnName"].ToString(),
                            type = coltype == "3" ? "labeldecimal" : coltype == "2" ? "labelnumber" : coltype == "4" ? "labeldate" : "label",
                            ColumnType = coltype,
                            width = Convert.ToInt32(dtResult.Rows[i]["Width"].ToString()),
                            align = dtResult.Rows[i]["Alignment"].ToString() == "1" ? "left" : dtResult.Rows[i]["Alignment"].ToString() == "2" ? "right" : "center",
                            visible = dtResult.Rows[i]["Visible"].ToString() == "1" ? true : false,
                            EnableColumnMenu = dtResult.Rows[i]["EnableColumnMenu"].ToString() == "1" ? true : false,
                            ShowinColumnOption = dtResult.Rows[i]["ShowinColumnOption"].ToString() == "0" ? false : true,
                            Total = dtResult.Rows[i]["Total"].ToString() == "0" ? true : false,
                            TotalYN = dtResult.Rows[i]["TotalYN"].ToString(),
                            EnableSum = dtResult.Rows[i]["EnableSum"].ToString() == "1" ? true : false,
                            EnableAvg = dtResult.Rows[i]["EnableAvg"].ToString() == "1" ? true : false,
                            EnableCount = dtResult.Rows[i]["EnableCount"].ToString() == "1" ? true : false,
                            EnableUnique = dtResult.Rows[i]["EnableUnique"].ToString() == "1" ? true : false,
                            ClickPopup = dtResult.Rows[i]["ClickPopup"].ToString() == "1" ? true : false,
                            precision = dtResult.Rows[i]["precision"].ToString(),
                            PrintYN = dtResult.Rows[i]["PrintYN"].ToString() == "1" ? true : false,
                            Printwidth = Convert.ToInt32(dtResult.Rows[i]["PrintWidth"].ToString()),
                            PrintColumnName = dtResult.Rows[i]["PrintColumnName"].ToString(),
                        });
                    }
                    list.Add(new
                    {
                        MsgID = "0",
                        Message = "Saved Successfully",
                        ColumnData = Columnlist
                    });
                    return Ok(list);
                }
            }
            catch(Exception ex)
            {
                bl.BL_WriteErrorMsginLog("Report", "columnsettings/Savecolumnsettings", ex.Message);
            }
            return Ok();
        }
        [HttpPost]
        [Route("api/columnsettings/Savetransactioncolumnsettings")]
        public IHttpActionResult saveTransactionColumnData(TransactionColumnSettings ColumnSettingData)
        {
            try
            {
                if (ColumnSettingData != null)
                {
                    var list = new List<object>();
                    foreach (ColumnSettingsModel item in ColumnSettingData.ColumnSettings)
                    {
                        bl.BL_ExecuteParamSP("uspSaveGendralColumnSettings", 1, ColumnSettingData.FormID, ColumnSettingData.TableID,
                            item.ColumnID, ColumnSettingData.FormType, item.DisplayColumnName, item.Width, item.Visible);
                    }
                    list.Add(new
                    {
                        MsgID = "0",
                        Message = "Saved Successfully",                        
                    });
                    return Ok(list);
                }
            }
            catch (Exception ex)
            {
                bl.BL_WriteErrorMsginLog("Report", "columnsettings/Savecolumnsettings", ex.Message);
            }
            return Ok();
        }
        [HttpGet]
        [Route("api/columnsettings/updatecolumnwidth")]
        public IHttpActionResult updateGendralColumnwdith(string FormID, string TableID, string FormorReport, string ColumnID,string ColumnName,string Width)
        {
            try
            {
                bl.BL_ExecuteParamSP("uspSaveGendralColumnSettings", 2, FormID, TableID, ColumnID, FormorReport,
                    ColumnName, Width);
            }
            catch(Exception ex)
            {
                bl.BL_WriteErrorMsginLog("Report", "columnsettings/updatecolumnwidth", ex.Message);
            }
            return Ok();
        }
        public class MailExportRequest
        {
            public string ToEmails { get; set; }   // comma / semicolon separated
            public string FileName { get; set; }
            public string FileBase64 { get; set; }
            public string ReportName { get; set; }
            public string Addinmaster { get; set; }
            public string UserID { get; set; }
        }

        [HttpPost]
        [Route("api/reportexport/mailexcel")]
        public IHttpActionResult MailExportedExcel([FromBody] MailExportRequest req)
        {
            try
            {
                if (req == null || string.IsNullOrWhiteSpace(req.ToEmails) || string.IsNullOrWhiteSpace(req.FileBase64))
                    return BadRequest("Email address and Excel data are required.");
                
                var emails = req.ToEmails.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries)
                    .Select(e => e.Trim()).Where(e => e.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                var emailRegex = new System.Text.RegularExpressions.Regex(@"^[^@\s,;]+@[^@\s,;]+\.[^@\s,;]+$");
                if (emails.Count == 0 || emails.Any(e => !emailRegex.IsMatch(e)))
                    return BadRequest("Invalid email address.");

                // Excel File Location
                string pdfFilePath = AppDomain.CurrentDomain.BaseDirectory + "\\reportexport\\";
                if (!Directory.Exists(pdfFilePath)) Directory.CreateDirectory(pdfFilePath);

                // Keep only a safe file name (no path characters)
                string baseName = System.IO.Path.GetFileNameWithoutExtension(req.FileName ?? "Report");
                foreach (char c in System.IO.Path.GetInvalidFileNameChars()) baseName = baseName.Replace(c, '_');
                if (string.IsNullOrWhiteSpace(baseName)) baseName = "Report";
                string savedName = baseName + ".xlsx";
                string fullPath = System.IO.Path.Combine(pdfFilePath, savedName);
                
                System.IO.File.WriteAllBytes(fullPath, Convert.FromBase64String(req.FileBase64));
                DataTable dtMailData = bl.BL_ExecuteParamSP("uspGetMailId", 0, 0);
                
                string from = dtMailData.Rows[0][0].ToString();
                if (string.IsNullOrEmpty(from))
                {
                    return BadRequest("From Email not found");
                }
                string passkey = clsEncryptDecrypt.Decrypt(dtMailData.Rows[1][0].ToString());
                string strsmtpServer= dtMailData.Rows[3][0].ToString();

                //var cfg = System.Configuration.ConfigurationManager.AppSettings;
                //string from = cfg["MailFrom"];
                //using (var msg = new System.Net.Mail.MailMessage())
                //{
                //    msg.From = new System.Net.Mail.MailAddress(from);
                //    foreach (var e in emails) msg.To.Add(e);
                //    msg.Subject = (string.IsNullOrWhiteSpace(req.ReportName) ? "Report" : req.ReportName) + " - Excel Export";
                //    msg.Body = "Please find the attached report.";
                //    msg.Attachments.Add(new System.Net.Mail.Attachment(fullPath));
                //    using (var smtp = new System.Net.Mail.SmtpClient(strsmtpServer))
                //    {
                //        smtp.EnableSsl = string.Equals(cfg["MailEnableSsl"], "true", StringComparison.OrdinalIgnoreCase);
                //        if (!string.IsNullOrEmpty(cfg["MailUser"]))
                //            smtp.Credentials = new NetworkCredential(cfg["MailUser"], cfg["MailPassword"]);
                //        smtp.Send(msg);
                //    }
                //}

                #region Create Mail Master
                string BindAllEmail = "";
                foreach (var e in emails)
                    BindAllEmail += e + ",";
                bl.BL_ExecuteParamSP("uspCreateMailMaster", BindAllEmail, req.UserID);
                #endregion

                //Mail Triggering
                string MailBody = "Dear Sir/Madam,<br/> Please find the requested report attached for your reference.";
                using (MailMessage mail = new MailMessage())
                {
                    using (SmtpClient SmtpServer = new SmtpClient(strsmtpServer))//"smtp.gmail.com"
                    {
                        using (Attachment attachment = new Attachment(fullPath))
                        {

                            mail.From = new MailAddress(from);
                            //mail.To.Add(strToID);
                            foreach (var e in emails) mail.To.Add(e);
                            mail.Subject = baseName;
                            mail.IsBodyHtml = true;
                            mail.Body = MailBody;

                            mail.Attachments.Add(attachment);
                            SmtpServer.Port = 587;
                            SmtpServer.Host = strsmtpServer;//"smtp.gmail.com"
                            SmtpServer.UseDefaultCredentials = false;
                            // Same mailbox as the server's own mails: use the protected Web.config secret
                            // (rotated by Deploy\Rotate-Secrets.ps1). A different mailbox configured by the
                            // company still uses the password saved in Application Config.

                            SmtpServer.Credentials = new System.Net.NetworkCredential(from, passkey);
                            SmtpServer.EnableSsl = true;
                            SmtpServer.DeliveryMethod = SmtpDeliveryMethod.Network;
                            SmtpServer.Send(mail);

                        }
                    }
                    //Obj_MDI.ShowMessage("Mail Sent Successfully", GKS_BL.ToolStripInfoMsg);
                }
                return Ok(new { Message = "Mail sent successfully", File = savedName });
            }
            catch (Exception ex)
            {
                bl.BL_WriteErrorMsginLog("Report", "reportexport/mailexcel", ex.Message);
                return InternalServerError(new Exception("Unable to send mail."));
            }
        }
        //Excel File Location : string pdfFilePath = AppDomain.CurrentDomain.BaseDirectory + "\\reportexport\\";
    }
}   
