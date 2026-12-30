using SampWebApi.BuisnessLayer;
using SampWebApi.Models;
using SampWebApi.Utility;
using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Web;
using System.Web.Http;
using System.Windows.Forms;

namespace SampWebApi.Controllers
{
    public class ProductGroupMappingController : ApiController
    {
        clsBusinessLayer bl = new clsBusinessLayer();
        public DataTable dtDenominationPMDetail = new DataTable();
        DataTable dtMopDetails = new DataTable("MOP"), dtDetail = new DataTable("CollectionDetail"), dtHeader = new DataTable("CollectionHeader");

        [HttpGet]
        [Route("api/productgroup/get")]
        public IHttpActionResult GetProductGroup()
        {
            try
            {
                DataTable DDT = bl.BL_ExecuteParamSP("uspGetProductGroup");
                List<CustomerVendorModel> list = new List<CustomerVendorModel>();
                for (int i = 0; i < DDT.Rows.Count; i++)
                {
                    list.Add(new CustomerVendorModel
                    {
                        ID = DDT.Rows[i]["ID"].ToString(),
                        Name = DDT.Rows[i]["Name"].ToString()
                    });
                }
                return Ok(list);
            }
            catch (Exception ex)
            {
                bl.BL_WriteErrorMsginLog("AllMaster", "productgroup/get", ex.Message);
            }
            return Ok();
        }

        [HttpGet]
        [Route("api/productgroup/getitems")]
        public IHttpActionResult GetProductGroupItems(string MfrID = "", string BrandID = "",
            string CategoryID = "", string ProductID = "")
        {
            try
            {
                DataTable DDT = bl.BL_ExecuteParamSP("uspGetProductGroupItems",
                    MfrID ?? "", BrandID ?? "", CategoryID ?? "", ProductID ?? "");
                return Ok(DDT);
            }
            catch (Exception ex)
            {
                bl.BL_WriteErrorMsginLog("AllMaster", "productgroup/getitems", ex.Message);
            }
            return Ok();
        }

        [HttpPost]
        [Route("api/productgroup/save")]
        public IHttpActionResult SaveProductGroup(ProductGroupMappingModel model)
        {
            short groupID;
            if (model == null || !short.TryParse(model.ProductGroupID, out groupID) || string.IsNullOrEmpty(model.ProductID))
                return BadRequest("Select a product group and at least one product");

            try
            {
                bl.BL_ExecuteParamSP("uspSaveProductGroupMapping",
                    model.ProductGroupID, model.ProductID, model.UserID);
                return Ok("Saved");
            }
            catch(Exception ex)
            {
                bl.BL_WriteErrorMsginLog("AllMaster", "productgroup/save", ex.Message);
                return InternalServerError(ex);
            }
        }

        [HttpGet]
        [Route("api/productgroup/getmapped")]
        public IHttpActionResult GetMappedItems(short ProductGroupID)
        {
            try
            {
                return Ok(bl.BL_ExecuteParamSP("uspGetProductGroupMappedItems", ProductGroupID));
            }
            catch(Exception ex)
            {
                bl.BL_WriteErrorMsginLog("AllMaster", "productgroup/getmapped", ex.Message);
                return InternalServerError(ex);
            }
          
        }
        
    }
}
