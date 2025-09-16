using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Web;
using System.Web.Mvc;
using Newtonsoft.Json;
using Scaipl.ADASLibraries.BusinessLayer;
using Scaipl.ADASLibraries.InterfaceLayer;
using Scaipl.CommonLibraries.InterfaceLayer;
using Scaipl.ADASLibraries.SystemLogger;
using Scaipl.ADASLibraries.MasterConfiguration;
using Rotativa;
using Rotativa.Options;

namespace ADASWebApi.Controllers
{
    public class HomeController : Controller
    {
        //GET: Home

        public ActionResult Index()
        {
            ViewBag.Title = "Home Page";
            return View();
        }
        public string Report(string ReportName, string FileName)
        {
            string FilePath = string.Empty;
            try
            {
                string footer = "--footer-right \"  Page: [page] of [toPage]\"" + " --footer-line --footer-font-size \"9\" --footer-spacing 6 --footer-font-name \"calibri light\"";
                if (!Directory.Exists(Path.Combine(Server.MapPath("/reports"))))
                {
                    Directory.CreateDirectory(Path.Combine(Server.MapPath("/reports")));
                }
                FileName = FileName.Replace("/", "");
                var filePath = Path.Combine(Server.MapPath("/reports"), FileName);

                FilePath = filePath;
                //ReportName = Regex.Replace("Report_" + ReportName.ToString(), @"\s+", "").Trim();
                ReportName = Regex.Replace("Report_1", @"\s+", "").Trim();

                ActionAsPdf pdfResult = new ActionAsPdf(ReportName, new
                {
                    ReportName = ReportName,
                    FileName = FileName
                })
                {
                    FileName = FileName,
                    PageSize = Size.A4,
                    PageOrientation = Orientation.Landscape,
                    PageMargins = new Margins(12, 12, 12, 12),// it’s in millimeters
                    PageWidth = 180,
                    PageHeight = 297,
                    CustomSwitches = footer,
                    SaveOnServerPath = filePath,
                };
                byte[] binary = pdfResult.BuildFile(this.ControllerContext);
                File(binary, "application/pdf");
                // }
            }
            catch (OutOfMemoryException o)
            {
                Logger.Write("Error in call action " + ReportName, SystemPersistents.ErrorLoger.ADASWebAPI);
                throw o;
            }
            catch (Exception ex)
            {
                Logger.Write("Error in call action " + ReportName, SystemPersistents.ErrorLoger.ADASWebAPI);
                throw ex;
            }
            return FilePath;
        }

        public ActionResult Report_1(string FileName)
        {
            ReportIL filter = new ReportIL();
            Logger.Write("Step0", SystemPersistents.ErrorLoger.ADASWebAPI);
            #region Read Json
            var filePath = Path.Combine(Server.MapPath("/reports"), FileName.Replace(".pdf", ".json"));
            using (StreamReader r = new StreamReader(filePath))
            {
                string json = r.ReadToEnd();
                filter = JsonConvert.DeserializeObject<ReportIL>(json);
            }
            try
            {
                if (System.IO.File.Exists(filePath))
                {
                    System.IO.File.Delete(filePath);
                }
            }
            catch (Exception)
            {

            }
            #endregion
            filter.FilterQuery = "WHERE 1=1 ";
            //if (filter.VehicleList != "0")
            //{
            //    filter.FilterQuery = filter.FilterQuery + "AND VehicleId IN (" + filter.VehicleList + ") ";
            //}
            if (filter.VehicleId != 0)
            {
                filter.FilterQuery = filter.FilterQuery + "AND VehicleId = " + filter.VehicleId + " ";
            }
            filter.FilterQuery = filter.FilterQuery + "AND CurrentDateTime between  CONVERT(DATETIME,'" + filter.FromDate + "') AND CONVERT(DATETIME,'" + filter.ToDate + "')";
            //}
            ViewBag.ReportName = "Tracking Details Report";
            //List<VSDSDataPacketIL> VSDSData = VSDSDataPacketBL.GetFilterData(filter);
            //Logger.Write("Step1 blank " + filter.StartDateTime + "  " + filter.EndDateTime + "      "+ filter.FilterQuery, SystemPersistents.ErrorLoger.VSDSBackOfficeAPI);
            List<PatrollingVehicleTrackingIL> AdasData = PatrollingVehicleTrackingBL.GetFilterReportData(filter);
            Logger.Write("Step1" + AdasData.Count, SystemPersistents.ErrorLoger.ADASWebAPI);
            //List<LocationIL> location = LocationBL.GetActive();
            //Logger.Write("Step2"+location.Count, SystemPersistents.ErrorLoger.VSDSBackOfficeAPI);
            //if (filter.DirectionList == "0")
            //{
            //    filter.DirectionName = "All";
            //}
            //else
            //{
            //    List<string> directionIds = filter.DirectionList.Split(',').ToList();
            //    foreach (var val in directionIds)
            //    {
            //        var filtered = Enum.GetName(typeof(Persistents.DirectionType), (Persistents.DirectionType)Convert.ToInt16(val));
            //        filter.DirectionName = filter.DirectionName + ',' + filtered;
            //    }
            //    filter.DirectionName = filter.DirectionName.Remove(0, 1);
            //    //filter.DirectionName = Enum.GetName(typeof(Persistents.DirectionType), (Persistents.DirectionType)filter.DirectionId);
            //}

            ViewBag.Filter = filter;
            //Logger.Write("Done" + location.Count, SystemPersistents.ErrorLoger.VSDSBackOfficeAPI);
            return View(AdasData);
        }
    }
}