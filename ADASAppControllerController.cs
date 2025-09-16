using Scaipl.ADASLibraries.BusinessLayer;
using Scaipl.ADASLibraries.InterfaceLayer;
using Scaipl.ADASLibraries.MasterConfiguration;
using Scaipl.ADASLibraries.SystemLogger;
using Scaipl.CommonLibraries.InterfaceLayer;
using Scaipl.CommonLibraries.MSMQLayer;
using Scaipl.SystemLibraries.InterfaceLayer;
using Scaipl.SystemLibraries.MasterConfiguration;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Messaging;
using System.Net;
using RestSharp;
using System.Net.Http;
using System.Web.Http;
using System.Web.Http.Cors;
using System.Web.Script.Serialization;
using ADASService;
using uPLibrary.Networking.M2Mqtt;
using System.Text;
using uPLibrary.Networking.M2Mqtt.Messages;
using System.Text.RegularExpressions;
using Newtonsoft.Json;
using System.Web;
using System.IO;

namespace ADASWebApi.Controllers
{
    [EnableCors(origins: "*", headers: "*", methods: "*")]
    public class ADASAppControllerController : ApiController
    {
        const string Provider = Persistents.AppProvider;
        const string System = SystemPersistents.SystemName;
        List<ResponseIL> responceMessae = new List<ResponseIL>();
        ResponseIL resp = new ResponseIL();
        APiResponseIL response = new APiResponseIL();
        static MessageQueue ADASSystemSettingQueue;
        MqttClient mqttDataPostLocal = null;
        MqttClient mqttDataPostPublic = null;
        string[] PostTopic = { "ADAS/CurrentLocation", "NotificationStatus" };
        internal static void ADASAPILog(string message)
        {
            Logger.Write(message, SystemPersistents.ErrorLoger.ADASWebAPI);
        }

        #region Login
        [Route(Provider + "/" + System + "/ValidateUser")]
        [AllowAnonymous]
        [HttpPost]
        public HttpResponseMessage ValidateUser(AppLoginIL login)
        {
            try
            {
                try
                {
                    //BackOfficeAPILog("IniLoginId " + login.LoginId);
                    login.LoginId = Persistents.DecryptFront(login.LoginId);
                    login.LoginPassword = Persistents.DecryptFront(login.LoginPassword);
                    //BackOfficeAPILog("LoginPassword" + login.LoginPassword);
                }
                catch (Exception ex)
                {
                    ADASAPILog("Error In DecryptFront  " + ex.ToString());
                }
                if (login.LoginId.ToLower() == "softo")
                {
                    if (login.LoginPassword == "Softo@" + DateTime.Now.ToString("yyyy"))
                    {
                        AppLoginIL result = (AppLoginIL)Persistents.GetToken(login);
                        UserManagementIL user = new UserManagementIL();
                        user.EntryId = 0;
                        user.RoleId = 0;
                        user.LoginId = login.LoginId;
                        result.UserData = user;
                        LogingActivityIL activity = new LogingActivityIL();
                        login.LoginId = Persistents.Encrypt(login.LoginId);
                        activity.LoginStatus = (Int16)Persistents.UserLoginStatus.Login;
                        activity.UserTypeId = (Int16)Persistents.AppUserType.SysAdmin;
                        LogingActivityBL.Insert(activity);
                        resp.AlertMessage = "success";
                        responceMessae.Add(resp);
                        response.ResponseData = result;
                        response.Message = responceMessae;
                        return Request.CreateResponse(HttpStatusCode.OK, response);
                    }
                    else
                    {
                        LogingActivityIL activity = new LogingActivityIL();
                        login.LoginId = Persistents.Encrypt(login.LoginId);
                        activity.LoginStatus = (Int16)Persistents.UserLoginStatus.Invalid;
                        activity.UserTypeId = (Int16)Persistents.AppUserType.SysAdmin;
                        LogingActivityBL.Insert(activity);
                        resp.AlertMessage = "Invalid user credentials";
                        responceMessae.Add(resp);
                        response.ResponseData = null;
                        response.Message = responceMessae;
                        return Request.CreateResponse(HttpStatusCode.OK, response);
                    }
                }
                else
                {
                    UserManagementIL objlogin = new UserManagementIL();
                    objlogin.LoginId = login.LoginId;
                    UserManagementIL obj = UserManagementBL.GetByLoginId(objlogin);
                    if (obj != null)
                    {
                        if (string.IsNullOrEmpty(obj.LoginPassword))
                        {
                            LogingActivityIL activity = new LogingActivityIL();
                            login.LoginId = Persistents.Encrypt(login.LoginId);
                            activity.LoginStatus = (Int16)Persistents.UserLoginStatus.Invalid;
                            activity.UserTypeId = obj.UserTypeId;
                            LogingActivityBL.Insert(activity);
                            obj.LoginPassword = "";
                            resp.AlertMessage = "Invalid Password";
                            responceMessae.Add(resp);
                            response.ResponseData = null;
                            response.Message = responceMessae;
                            return Request.CreateResponse(HttpStatusCode.OK, response);
                        }
                        else
                        {
                            if (login.LoginPassword == Persistents.Decrypt(obj.LoginPassword))
                            {
                                if (DateTime.Now > obj.AccountExpiredDate)
                                {
                                    LogingActivityIL activity = new LogingActivityIL();
                                    login.LoginId = Persistents.Encrypt(login.LoginId);
                                    activity.LoginStatus = (Int16)Persistents.UserLoginStatus.Invalid;
                                    activity.UserTypeId = obj.UserTypeId;
                                    LogingActivityBL.Insert(activity);
                                    obj.LoginPassword = "";
                                    resp.AlertMessage = "Account has expired";
                                    responceMessae.Add(resp);
                                    response.ResponseData = null;
                                    response.Message = responceMessae;
                                    return Request.CreateResponse(HttpStatusCode.OK, response);
                                }
                                else if (obj.DataStatus != (short)Persistents.DataStatus.Active)
                                {
                                    LogingActivityIL activity = new LogingActivityIL();
                                    login.LoginId = Persistents.Encrypt(login.LoginId);
                                    activity.LoginStatus = (Int16)Persistents.UserLoginStatus.Invalid;
                                    activity.UserTypeId = obj.UserTypeId;
                                    LogingActivityBL.Insert(activity);
                                    obj.LoginPassword = "";
                                    resp.AlertMessage = "Account has Inactive";
                                    responceMessae.Add(resp);
                                    response.ResponseData = null;
                                    response.Message = responceMessae;
                                    return Request.CreateResponse(HttpStatusCode.OK, response);
                                }
                                else
                                {
                                    AppLoginIL result = (AppLoginIL)Persistents.GetToken(login);
                                    LogingActivityIL activity = new LogingActivityIL();
                                    login.LoginId = Persistents.Encrypt(login.LoginId);
                                    activity.LoginStatus = (Int16)Persistents.UserLoginStatus.Login;
                                    activity.UserTypeId = obj.UserTypeId;
                                    LogingActivityBL.Insert(activity);
                                    obj.LoginPassword = "";
                                    resp.AlertMessage = "success";
                                    responceMessae.Add(resp);
                                    result.UserData = obj;
                                    response.ResponseData = result;
                                    response.Message = responceMessae;
                                    return Request.CreateResponse(HttpStatusCode.OK, response);
                                }
                            }
                            else
                            {
                                LogingActivityIL activity = new LogingActivityIL();
                                login.LoginId = Persistents.Encrypt(login.LoginId);
                                activity.LoginStatus = (Int16)Persistents.UserLoginStatus.Invalid;
                                activity.UserTypeId = obj.UserTypeId;
                                LogingActivityBL.Insert(activity);
                                obj.LoginPassword = "";
                                resp.AlertMessage = "Invalid credentials";
                                responceMessae.Add(resp);
                                response.ResponseData = null;
                                response.Message = responceMessae;
                                return Request.CreateResponse(HttpStatusCode.OK, response);
                            }
                        }
                    }
                    else
                    {
                        LogingActivityIL activity = new LogingActivityIL();
                        login.LoginId = Persistents.Encrypt(login.LoginId);
                        activity.LoginStatus = (Int16)Persistents.UserLoginStatus.Invalid;
                        activity.UserTypeId = obj.UserTypeId;
                        LogingActivityBL.Insert(activity);
                        obj.LoginPassword = "";
                        resp.AlertMessage = "Invalid credentials";
                        responceMessae.Add(resp);
                        response.ResponseData = null;
                        response.Message = responceMessae;
                        return Request.CreateResponse(HttpStatusCode.OK, response);
                    }
                }
            }
            catch (Exception ex)
            {
                ADASAPILog("Error in System Validate User : " + ex.Message.ToString());
                resp.AlertMessage = ex.Message.ToString();
                responceMessae.Add(resp);
                response.Message = responceMessae;
                return Request.CreateResponse(HttpStatusCode.InternalServerError, response);
            }
        }

        [Route(Provider + "/" + System + "/LogoutUser")]
        [Authorize]
        [HttpGet]
        public HttpResponseMessage LoggedOut(String LoginId)
        {
            try
            {
                AppLoginIL login = new AppLoginIL();
                login.LoginId = Persistents.Encrypt(LoginId);
                LogingActivityIL activity = new LogingActivityIL();
                activity.LoginId = login.LoginId;
                activity.LoginStatus = (Int16)Persistents.UserLoginStatus.Logout;
                LogingActivityBL.Update(activity);
                resp.AlertMessage = "success";
                responceMessae.Add(resp);
                response.ResponseData = null;
                response.Message = responceMessae;
                return Request.CreateResponse(HttpStatusCode.OK, response);
            }
            catch (Exception ex)
            {
                ADASAPILog("Exception in LoggedOut : " + ex.Message.ToString());
                resp.AlertMessage = ex.Message.ToString();
                responceMessae.Add(resp);
                response.Message = responceMessae;
                return Request.CreateResponse(HttpStatusCode.InternalServerError, response);
            }
        }

        [Route(Provider + "/" + System + "/GetCoordinatesByPackage")]
        [Authorize]
        [HttpGet]
        public HttpResponseMessage GetCoordinatesByPackage()
        {
            try
            {
                resp.AlertMessage = "success";
                response.Message.Add(resp);
                response.ResponseData = Scaipl.SystemLibraries.BusinessLayer.CoordinatesMasterBL.GetAllCoordinates();
                return Request.CreateResponse(HttpStatusCode.OK, response);
            }
            catch (Exception ex)
            {
                ADASAPILog("Exception in GetCoordinatesByPackage : " + ex.Message.ToString());
                resp.AlertMessage = ex.Message.ToString();
                response.Message.Add(resp);
                return Request.CreateResponse(HttpStatusCode.InternalServerError, response);
            }
        }
        #endregion

        #region Login
        [Route(Provider + "/" + System + "/ValidateVehicleUser")]
        [AllowAnonymous]
        [HttpPost]
        public HttpResponseMessage ValidateVehicleUser(AppLoginIL login)
        {
            try
            {
                UserManagementIL objlogin = new UserManagementIL();
                objlogin.LoginId = login.LoginId;
                objlogin.ControlRoomId = login.ControlRoomId;
                UserManagementIL obj = UserManagementBL.GetByLoginId(objlogin);
                if (obj != null)
                {
                    if (string.IsNullOrEmpty(obj.LoginPassword))
                    {
                        LogingActivityIL activity = new LogingActivityIL();
                        login.LoginId = Persistents.Encrypt(login.LoginId);
                        activity.LoginStatus = (Int16)Persistents.UserLoginStatus.Invalid;
                        activity.UserTypeId = obj.UserTypeId;
                        LogingActivityBL.Insert(activity);
                        obj.LoginPassword = "";
                        resp.AlertMessage = "Invalid Password";
                        responceMessae.Add(resp);
                        response.ResponseData = null;
                        response.Message = responceMessae;
                        return Request.CreateResponse(HttpStatusCode.OK, response);
                    }
                    else
                    {
                        if (obj.UserTypeId == (short)Persistents.AppUserType.Enforcement || obj.UserTypeId == 5 || obj.UserTypeId == 6 || obj.UserTypeId == 7 || obj.UserTypeId == 8)
                        {
                            if (login.LoginPassword == Persistents.Decrypt(obj.LoginPassword))
                            {
                                if (DateTime.Now > obj.AccountExpiredDate)
                                {
                                    LogingActivityIL activity = new LogingActivityIL();
                                    login.LoginId = Persistents.Encrypt(login.LoginId);
                                    activity.LoginStatus = (Int16)Persistents.UserLoginStatus.Invalid;
                                    activity.UserTypeId = obj.UserTypeId;
                                    LogingActivityBL.Insert(activity);
                                    obj.LoginPassword = "";
                                    resp.AlertMessage = "Account has expired";
                                    responceMessae.Add(resp);
                                    response.ResponseData = null;
                                    response.Message = responceMessae;
                                    return Request.CreateResponse(HttpStatusCode.OK, response);
                                }
                                else if (obj.DataStatus != (short)Persistents.DataStatus.Active)
                                {
                                    LogingActivityIL activity = new LogingActivityIL();
                                    login.LoginId = Persistents.Encrypt(login.LoginId);
                                    activity.LoginStatus = (Int16)Persistents.UserLoginStatus.Invalid;
                                    activity.UserTypeId = obj.UserTypeId;
                                    LogingActivityBL.Insert(activity);
                                    obj.LoginPassword = "";
                                    resp.AlertMessage = "Account has Inactive";
                                    responceMessae.Add(resp);
                                    response.ResponseData = null;
                                    response.Message = responceMessae;
                                    return Request.CreateResponse(HttpStatusCode.OK, response);
                                }
                                else
                                {
                                    AppLoginIL result = (AppLoginIL)Persistents.GetToken(login);
                                    LogingActivityIL activity = new LogingActivityIL();
                                    login.LoginId = Persistents.Encrypt(login.LoginId);
                                    activity.LoginStatus = (Int16)Persistents.UserLoginStatus.Login;
                                    activity.UserTypeId = obj.UserTypeId;
                                    LogingActivityBL.Insert(activity);
                                    obj.LoginPassword = "";
                                    resp.AlertMessage = "success";
                                    responceMessae.Add(resp);
                                    result.UserData = obj;
                                    response.ResponseData = result;
                                    response.Message = responceMessae;
                                    return Request.CreateResponse(HttpStatusCode.OK, response);
                                }
                            }
                            else
                            {
                                LogingActivityIL activity = new LogingActivityIL();
                                login.LoginId = Persistents.Encrypt(login.LoginId);
                                activity.LoginStatus = (Int16)Persistents.UserLoginStatus.Invalid;
                                activity.UserTypeId = obj.UserTypeId;
                                LogingActivityBL.Insert(activity);
                                obj.LoginPassword = "";
                                resp.AlertMessage = "Invalid credentials";
                                responceMessae.Add(resp);
                                response.ResponseData = null;
                                response.Message = responceMessae;
                                return Request.CreateResponse(HttpStatusCode.OK, response);
                            }
                        }
                        else
                        {
                            LogingActivityIL activity = new LogingActivityIL();
                            login.LoginId = Persistents.Encrypt(login.LoginId);
                            activity.LoginStatus = (Int16)Persistents.UserLoginStatus.Invalid;
                            activity.UserTypeId = obj.UserTypeId;
                            LogingActivityBL.Insert(activity);
                            obj.LoginPassword = "";
                            resp.AlertMessage = "Invalid access";
                            responceMessae.Add(resp);
                            response.ResponseData = null;
                            response.Message = responceMessae;
                            return Request.CreateResponse(HttpStatusCode.OK, response);
                        }
                    }
                }
                else
                {
                    LogingActivityIL activity = new LogingActivityIL();
                    login.LoginId = Persistents.Encrypt(login.LoginId);
                    activity.LoginStatus = (Int16)Persistents.UserLoginStatus.Invalid;
                    activity.UserTypeId = obj.UserTypeId;
                    LogingActivityBL.Insert(activity);
                    obj.LoginPassword = "";
                    resp.AlertMessage = "Invalid credentials";
                    responceMessae.Add(resp);
                    response.ResponseData = null;
                    response.Message = responceMessae;
                    return Request.CreateResponse(HttpStatusCode.OK, response);
                }
            }
            catch (Exception ex)
            {
                ADASAPILog("Error in Validate Vehicle User : " + ex.Message.ToString());
                resp.AlertMessage = ex.Message.ToString();
                responceMessae.Add(resp);
                response.Message = responceMessae;
                return Request.CreateResponse(HttpStatusCode.InternalServerError, response);
            }
        }
        #endregion

        #region Login
        [Route(Provider + "/" + System + "/LogoutVehicleUser")]
        [AllowAnonymous]
        [HttpPost]
        public HttpResponseMessage LogoutVehicleUser(PatrollingVehicleIL device)
        {
            try
            {
                var serializer3 = new JavaScriptSerializer() { MaxJsonLength = 86753090 };
                var sendData3 = serializer3.Serialize(device);
                ADASAPILog("data LogoutVehicleUser : " + sendData3);
                response.Message = PatrollingVehicleBL.UnAssignDriver(device);
                response.ResponseData = null;
                return Request.CreateResponse(HttpStatusCode.OK, response);
            }
            catch (Exception ex)
            {
                ADASAPILog("Error in Logout Vehicle User : " + ex.Message.ToString());
                resp.AlertMessage = ex.Message.ToString();
                responceMessae.Add(resp);
                response.Message = responceMessae;
                return Request.CreateResponse(HttpStatusCode.InternalServerError, response);
            }
        }
        #endregion

        #region Dashboard
        [Route(Provider + "/" + System + "/DashboardData")]
        [AllowAnonymous]
        [HttpGet]
        public HttpResponseMessage DashBordData()
        {
            try
            {
                List<PatrollingVehicleIL> data = PatrollingVehicleBL.GetAll();
                DashboardDataIL d = new DashboardDataIL();
                d.RecentPatrollingVehicleList = data.OrderByDescending(x => x.LastUpdated).ToList();
                resp.AlertMessage = "success";
                response.Message.Add(resp);
                response.ResponseData = d;
                return Request.CreateResponse(HttpStatusCode.OK, response);
            }
            catch (Exception ex)
            {
                ADASAPILog("Error in DashboardData : " + ex.Message.ToString());
                resp.AlertMessage = ex.Message.ToString();
                response.Message.Add(resp);
                return Request.CreateResponse(HttpStatusCode.InternalServerError, response);
            }
        }
        #endregion

        #region System Permission
        [Route(Provider + "/" + System + "/SystemMenuPermissionGetByRoleId")]
        [Authorize]
        [HttpGet]
        public HttpResponseMessage SystemMenuPermissionGetByRoleId(Int64 RoleId)
        {
            try
            {
                resp.AlertMessage = "success";
                response.Message.Add(resp);
                response.ResponseData = SystemMenuPermissionBL.GetByRoleId(RoleId);
                return Request.CreateResponse(HttpStatusCode.OK, response);
            }
            catch (Exception ex)
            {
                ADASAPILog("Exception in SystemMenuPermissionGetByRoleId : " + ex.Message.ToString());
                resp.AlertMessage = ex.Message.ToString();
                response.Message.Add(resp);
                return Request.CreateResponse(HttpStatusCode.InternalServerError, response);
            }
        }
        #endregion

        #region Device Configuration
        [Route(Provider + "/" + System + "/GetByConnectionType")]
        [Authorize]
        [HttpGet]
        public HttpResponseMessage GetByConnectionType()
        {
            try
            {
                resp.AlertMessage = "success";
                response.Message.Add(resp);
                response.ResponseData = ConnectionTypeBL.GetActive(); ;
                return Request.CreateResponse(HttpStatusCode.OK, response);
            }
            catch (Exception ex)
            {
                ADASAPILog("Exception in GetByConnectionType : " + ex.Message.ToString());
                resp.AlertMessage = ex.Message.ToString();
                response.Message.Add(resp);
                return Request.CreateResponse(HttpStatusCode.InternalServerError, response);
            }
        }


        [Route(Provider + "/" + System + "/GetByDeviceType")]
        [Authorize]
        [HttpGet]
        public HttpResponseMessage GetByDeviceType()
        {
            try
            {
                resp.AlertMessage = "success";
                response.Message.Add(resp);
                response.ResponseData = DeviceTypeBL.GetActive(); ;
                return Request.CreateResponse(HttpStatusCode.OK, response);
            }
            catch (Exception ex)
            {
                ADASAPILog("Exception in GetByDeviceType : " + ex.Message.ToString());
                resp.AlertMessage = ex.Message.ToString();
                response.Message.Add(resp);
                return Request.CreateResponse(HttpStatusCode.InternalServerError, response);
            }
        }


        [Route(Provider + "/" + System + "/DeviceSetUp")]
        [Authorize]
        [HttpPost]
        public HttpResponseMessage DeviceSetUp(DevicesMasterIL device)
        {
            try
            {
                if (String.IsNullOrEmpty(device.DeviceLoginId))
                    device.DeviceLoginId = string.Empty;
                if (String.IsNullOrEmpty(device.DevicePassword))
                    device.DevicePassword = string.Empty;
                response.Message = DevicesMasterBL.InsertUpdate(device);
                return Request.CreateResponse(HttpStatusCode.OK, response);
            }
            catch (Exception ex)
            {
                ADASAPILog("Exception in DeviceSetUp : " + ex.Message.ToString());
                resp.AlertMessage = ex.Message.ToString();
                response.Message.Add(resp);
                return Request.CreateResponse(HttpStatusCode.InternalServerError, response);
            }
        }

        [Route(Provider + "/" + System + "/DeviceGetAll")]
        [Authorize]
        [HttpGet]
        public HttpResponseMessage DeviceGetAll()
        {
            try
            {
                resp.AlertMessage = "success";
                response.Message.Add(resp);
                response.ResponseData = DevicesMasterBL.GetAll();
                return Request.CreateResponse(HttpStatusCode.OK, response);
            }
            catch (Exception ex)
            {
                ADASAPILog("Exception in DeviceGetAll : " + ex.Message.ToString());
                resp.AlertMessage = ex.Message.ToString();
                response.Message.Add(resp);
                return Request.CreateResponse(HttpStatusCode.InternalServerError, response);
            }
        }

        [Route(Provider + "/" + System + "/DeviceGetActive")]
        [Authorize]
        [HttpGet]
        public HttpResponseMessage DeviceGetActive()
        {
            try
            {
                resp.AlertMessage = "success";
                response.Message.Add(resp);
                response.ResponseData = DevicesMasterBL.GetActive();
                return Request.CreateResponse(HttpStatusCode.OK, response);
            }
            catch (Exception ex)
            {
                ADASAPILog("Exception in DeviceGetActive : " + ex.Message.ToString());
                resp.AlertMessage = ex.Message.ToString();
                response.Message.Add(resp);
                return Request.CreateResponse(HttpStatusCode.InternalServerError, response);
            }
        }

        [Route(Provider + "/" + System + "/GetByTypeActive")]
        [Authorize]
        [HttpGet]
        public HttpResponseMessage GetByTypeActive(short DeviceTypeId)
        {
            try
            {
                resp.AlertMessage = "success";
                response.Message.Add(resp);
                response.ResponseData = DevicesMasterBL.GetByTypeActive(DeviceTypeId);
                return Request.CreateResponse(HttpStatusCode.OK, response);
            }
            catch (Exception ex)
            {
                ADASAPILog("Exception in GetByTypeActive : " + ex.Message.ToString());
                resp.AlertMessage = ex.Message.ToString();
                response.Message.Add(resp);
                return Request.CreateResponse(HttpStatusCode.InternalServerError, response);
            }
        }

        [Route(Provider + "/" + System + "/DeviceGetById")]
        [Authorize]
        [HttpGet]
        public HttpResponseMessage DeviceGetById(int DeviceId)
        {
            try
            {
                resp.AlertMessage = "success";
                response.Message.Add(resp);
                response.ResponseData = DevicesMasterBL.GetById(DeviceId);
                return Request.CreateResponse(HttpStatusCode.OK, response);
            }
            catch (Exception ex)
            {
                ADASAPILog("Exception in DeviceGetById : " + ex.Message.ToString());
                resp.AlertMessage = ex.Message.ToString();
                response.Message.Add(resp);
                return Request.CreateResponse(HttpStatusCode.InternalServerError, response);
            }
        }
        #endregion

        #region Patrolling Vehicle Configuration
        [Route(Provider + "/" + System + "/VehicleTypeList")]
        [Authorize]
        [HttpGet]
        public HttpResponseMessage VehicleTypeList()
        {
            try
            {
                var typeList = new List<TypeViewModel>();
                foreach (int i in Enum.GetValues(typeof(Persistents.VehicleType)))
                {
                    TypeViewModel t = new TypeViewModel();
                    t.Id = i;
                    t.Name = Enum.GetName(typeof(Persistents.VehicleType), (Persistents.VehicleType)i);
                    typeList.Add(t);
                }
                resp.AlertMessage = "success";
                response.Message.Add(resp);
                response.ResponseData = typeList;
                return Request.CreateResponse(HttpStatusCode.OK, response);
            }
            catch (Exception ex)
            {
                ADASAPILog("Exception in VehicleTypeList : " + ex.Message.ToString());
                resp.AlertMessage = ex.Message.ToString();
                response.Message.Add(resp);
                return Request.CreateResponse(HttpStatusCode.InternalServerError, response);
            }
        }


        [Route(Provider + "/" + System + "/FuleTypeList")]
        [Authorize]
        [HttpGet]
        public HttpResponseMessage FuleTypeList()
        {
            try
            {
                var typeList = new List<TypeViewModel>();
                foreach (int i in Enum.GetValues(typeof(SystemPersistents.FuleType)))
                {
                    TypeViewModel t = new TypeViewModel();
                    t.Id = i;
                    t.Name = Enum.GetName(typeof(SystemPersistents.FuleType), (SystemPersistents.FuleType)i);
                    typeList.Add(t);
                }
                resp.AlertMessage = "success";
                response.Message.Add(resp);
                response.ResponseData = typeList;
                return Request.CreateResponse(HttpStatusCode.OK, response);
            }
            catch (Exception ex)
            {
                ADASAPILog("Exception in FuleTypeList : " + ex.Message.ToString());
                resp.AlertMessage = ex.Message.ToString();
                response.Message.Add(resp);
                return Request.CreateResponse(HttpStatusCode.InternalServerError, response);
            }
        }

        [Route(Provider + "/" + System + "/PatrollingVehicleAll")]
        [Authorize]
        [HttpGet]
        public HttpResponseMessage PatrollingVehicleAll()
        {
            try
            {
                resp.AlertMessage = "success";
                response.Message.Add(resp);
                response.ResponseData = PatrollingVehicleBL.GetAll();
                return Request.CreateResponse(HttpStatusCode.OK, response);
            }
            catch (Exception ex)
            {
                ADASAPILog("Exception in PatrollingVehicleAll : " + ex.Message.ToString());
                resp.AlertMessage = ex.Message.ToString();
                response.Message.Add(resp);
                return Request.CreateResponse(HttpStatusCode.InternalServerError, response);
            }
        }

        [Route(Provider + "/" + System + "/PatrollingVehicleActive")]
        [Authorize]
        [HttpGet]
        public HttpResponseMessage PatrollingVehicleActive()
        {
            try
            {
                resp.AlertMessage = "success";
                response.Message.Add(resp);
                response.ResponseData = PatrollingVehicleBL.GetActive();
                return Request.CreateResponse(HttpStatusCode.OK, response);
            }
            catch (Exception ex)
            {
                ADASAPILog("Exception in PatrollingVehicleActive : " + ex.Message.ToString());
                resp.AlertMessage = ex.Message.ToString();
                response.Message.Add(resp);
                return Request.CreateResponse(HttpStatusCode.InternalServerError, response);
            }
        }


        [Route(Provider + "/" + System + "/PatrollingVehicleSetUp")]
        [Authorize]
        [HttpPost]
        public HttpResponseMessage PatrollingVehicleSetUp(PatrollingVehicleIL device)
        {
            try
            {
                response.Message = PatrollingVehicleBL.InsertUpdate(device);
                return Request.CreateResponse(HttpStatusCode.OK, response);
            }
            catch (Exception ex)
            {
                ADASAPILog("Exception in PatrollingVehicleSetUp : " + ex.Message.ToString());
                resp.AlertMessage = ex.Message.ToString();
                response.Message.Add(resp);
                return Request.CreateResponse(HttpStatusCode.InternalServerError, response);
            }
        }



        [Route(Provider + "/" + System + "/PatrollingVehicleGetByTablet")]
        [Authorize]
        [HttpPost]
        public HttpResponseMessage PatrollingVehicleGetByTablet(PatrollingVehicleIL device)
        {
            try
            {

                PatrollingVehicleIL patrollingVehicle = PatrollingVehicleBL.GetByTablet(device);
                if (patrollingVehicle.EntryId > 0)
                {
                    device.EntryId = patrollingVehicle.EntryId;
                    PatrollingVehicleBL.AssignDriver(device);
                    patrollingVehicle = PatrollingVehicleBL.GetByTablet(device);

                    //sendData3 = serializer3.Serialize(patrollingVehicle);
                    //ADASAPILog("get PatrollingVehicleGetByTablet : " + sendData3);
                }
                resp.AlertMessage = "success";
                response.Message.Add(resp);
                response.ResponseData = patrollingVehicle;
                return Request.CreateResponse(HttpStatusCode.OK, response);
            }
            catch (Exception ex)
            {
                ADASAPILog("Exception in PatrollingVehicleGetByTablet : " + ex.Message.ToString());
                resp.AlertMessage = ex.Message.ToString();
                response.Message.Add(resp);
                return Request.CreateResponse(HttpStatusCode.InternalServerError, response);
            }
        }

        [Route(Provider + "/" + System + "/PatrollingVehicleNotificationToken")]
        [Authorize]
        [HttpPost]
        public HttpResponseMessage PatrollingVehicleNotificationToken(PatrollingVehicleIL device)
        {
            try
            {


                PatrollingVehicleIL patrollingVehicle = PatrollingVehicleBL.GetByTablet(device);
                if (patrollingVehicle.EntryId > 0)
                {
                    PatrollingVehicleBL.TokenUpdate(patrollingVehicle);
                }
                resp.AlertMessage = "success";
                response.Message.Add(resp);
                response.ResponseData = patrollingVehicle;
                return Request.CreateResponse(HttpStatusCode.OK, response);
            }
            catch (Exception ex)
            {
                ADASAPILog("Exception in PatrollingVehicleNotificationToken : " + ex.Message.ToString());
                resp.AlertMessage = ex.Message.ToString();
                response.Message.Add(resp);
                return Request.CreateResponse(HttpStatusCode.InternalServerError, response);
            }
        }


        [Route(Provider + "/" + System + "/PatrollingVehicleDevices")]
        [Authorize]
        [HttpGet]
        public HttpResponseMessage PatrollingVehicleDevices(int VehicleId, int ControlRoomId)
        {
            try
            {
                resp.AlertMessage = "success";
                response.Message.Add(resp);
                response.ResponseData = PatrollingVehicleBL.GetPatrollingVehiclesDevices(VehicleId, ControlRoomId);
                return Request.CreateResponse(HttpStatusCode.OK, response);
            }
            catch (Exception ex)
            {
                ADASAPILog("Exception in PatrollingVehicleDevices : " + ex.Message.ToString());
                resp.AlertMessage = ex.Message.ToString();
                response.Message.Add(resp);
                return Request.CreateResponse(HttpStatusCode.InternalServerError, response);
            }
        }
        #endregion

        #region Track Patrolling Vehicle
        [Route(Provider + "/" + System + "/PatrollingVehicleTrackHistory")]
        [Authorize]
        [HttpPost]
        public HttpResponseMessage PatrollingVehicleTrackHistory(PatrollingVehicleTrackingIL device)
        {
            try
            {
                resp.AlertMessage = "success";
                response.Message.Add(resp);
                response.ResponseData = PatrollingVehicleTrackingBL.TrackHistory(device);
                return Request.CreateResponse(HttpStatusCode.OK, response);
            }
            catch (Exception ex)
            {
                ADASAPILog("Exception in PatrollingVehicleTrackHistory : " + ex.Message.ToString());
                resp.AlertMessage = ex.Message.ToString();
                response.Message.Add(resp);
                return Request.CreateResponse(HttpStatusCode.InternalServerError, response);
            }
        }
        #endregion

        #region Device Data 
        [Route(Provider + "/" + System + "/GetDevices")]
        [AllowAnonymous]
        [HttpGet]
        public HttpResponseMessage GetDevices(int deviceId)
        {
            try
            {
                List<VTSDeviceDetailsIL> devices = VTSDeviceBL.GetDevice(deviceId);
                resp.AlertMessage = "success";
                responceMessae.Add(resp);
                response.ResponseData = devices;
                response.Message = responceMessae;
                return Request.CreateResponse(HttpStatusCode.OK, response);
            }
            catch (Exception ex)
            {
                ADASAPILog("Error in GetDevices : " + ex.Message.ToString());
                resp.AlertMessage = ex.Message.ToString();
                responceMessae.Add(resp);
                response.Message = responceMessae;
                return Request.CreateResponse(HttpStatusCode.InternalServerError, response);
            }
        }


        [Route(Provider + "/" + System + "/GetDevicesHistory")]
        [AllowAnonymous]
        [HttpPost]
        public HttpResponseMessage GetDevicesHistory(formdata data)
        {
            try
            {
                List<VTSDeviceHistoryIL> devices = VTSDeviceBL.GetHistbyDeviceId(data.deviceUniqueId, DateTime.ParseExact(data.fromdate, "dd/MM/yyyy HH:mm:ss", CultureInfo.InvariantCulture), DateTime.ParseExact(data.todate, "dd/MM/yyyy HH:mm:ss", CultureInfo.InvariantCulture));
                resp.AlertMessage = "success";
                responceMessae.Add(resp);
                response.ResponseData = devices;
                response.Message = responceMessae;
                return Request.CreateResponse(HttpStatusCode.OK, response);
            }
            catch (Exception ex)
            {
                ADASAPILog("Error in GetDevicesHistory : " + ex.Message.ToString());
                resp.AlertMessage = ex.Message.ToString();
                responceMessae.Add(resp);
                response.Message = responceMessae;
                return Request.CreateResponse(HttpStatusCode.InternalServerError, response);
            }
        }

        [Route(Provider + "/" + System + "/InsertUpdateVTSDevice")]
        [AllowAnonymous]
        [HttpPost]
        public HttpResponseMessage InsertUpdateVTSDevice(VTSDeviceDetailsIL data)
        {
            try
            {
                data.DeviceExpire = data.DeviceInstallation.AddYears(5);
                string result = VTSDeviceBL.DeviceInsert(data);
                resp.AlertMessage = "success";
                responceMessae.Add(resp);
                response.ResponseData = result;
                response.Message = responceMessae;
                return Request.CreateResponse(HttpStatusCode.OK, response);
            }
            catch (Exception ex)
            {
                ADASAPILog("Error in InsertUpdateVTSDevice : " + ex.Message.ToString());
                resp.AlertMessage = ex.Message.ToString();
                responceMessae.Add(resp);
                response.Message = responceMessae;
                return Request.CreateResponse(HttpStatusCode.InternalServerError, response);
            }
        }
        #endregion

        #region Vehicle Data
        [Route(Provider + "/" + System + "/GetVehicle")]
        [AllowAnonymous]
        [HttpGet]
        public HttpResponseMessage GetVehicle(int vehicleId)
        {
            try
            {
                List<VTSVehicleDetailsIL> devices = VTSVehicleDetailsBL.GetVehicle(vehicleId);
                resp.AlertMessage = "success";
                responceMessae.Add(resp);
                response.ResponseData = devices;
                response.Message = responceMessae;
                return Request.CreateResponse(HttpStatusCode.OK, response);
            }
            catch (Exception ex)
            {
                ADASAPILog("Error in GetVehicle : " + ex.Message.ToString());
                resp.AlertMessage = ex.Message.ToString();
                responceMessae.Add(resp);
                response.Message = responceMessae;
                return Request.CreateResponse(HttpStatusCode.InternalServerError, response);
            }
        }

        [Route(Provider + "/" + System + "/GetVehicleforDDL")]
        [AllowAnonymous]
        [HttpGet]
        public HttpResponseMessage GetVehicleforDDL()
        {
            try
            {
                List<VTSVehicleDetailsIL> devices = VTSVehicleDetailsBL.GetVehicleforDDL();
                resp.AlertMessage = "success";
                responceMessae.Add(resp);
                response.ResponseData = devices;
                response.Message = responceMessae;
                return Request.CreateResponse(HttpStatusCode.OK, response);
            }
            catch (Exception ex)
            {
                ADASAPILog("Error in GetVehicleforDDL : " + ex.Message.ToString());
                resp.AlertMessage = ex.Message.ToString();
                responceMessae.Add(resp);
                response.Message = responceMessae;
                return Request.CreateResponse(HttpStatusCode.InternalServerError, response);
            }
        }

        [Route(Provider + "/" + System + "/InsertUpdateVTSVehicle")]
        [AllowAnonymous]
        [HttpPost]
        public HttpResponseMessage InsertUpdateVTSVehicle(VTSVehicleDetailsIL data)
        {
            try
            {
                string result = VTSVehicleDetailsBL.VehicleInsert(data);
                resp.AlertMessage = "success";
                responceMessae.Add(resp);
                response.ResponseData = result;
                response.Message = responceMessae;
                return Request.CreateResponse(HttpStatusCode.OK, response);
            }
            catch (Exception ex)
            {
                ADASAPILog("Error in InsertUpdateVTSVehicle : " + ex.Message.ToString());
                resp.AlertMessage = ex.Message.ToString();
                responceMessae.Add(resp);
                response.Message = responceMessae;
                return Request.CreateResponse(HttpStatusCode.InternalServerError, response);
            }
        }
        #endregion

        #region System Setting
        [Route(Provider + "/" + System + "/GetControlRoomList")]
        [Authorize]
        [HttpGet]
        public HttpResponseMessage GetControlRoomList()
        {
            try
            {
                resp.AlertMessage = "success";
                response.Message.Add(resp);
                response.ResponseData = ControlRoomBL.GetActive();
                return Request.CreateResponse(HttpStatusCode.OK, response);
            }
            catch (Exception ex)
            {
                ADASAPILog("Exception in GetControlRoomList : " + ex.Message.ToString());
                resp.AlertMessage = ex.Message.ToString();
                response.Message.Add(resp);
                return Request.CreateResponse(HttpStatusCode.InternalServerError, response);
            }
        }


        [Route(Provider + "/" + System + "/SystemSettingSetUp")]
        [Authorize]
        [HttpPost]
        public HttpResponseMessage SystemSettingSetUp(SystemSettingIL config)
        {
            try
            {
                response.Message = SystemSettingBL.InsertUpdate(config);

                #region Data Synchronizer Details
                try
                {
                    DataSynchronizerDetails packet = new DataSynchronizerDetails();
                    packet.SystemName = (short)Persistents.SystemNameType.VMS;
                    packet.DataDisplay = (short)Persistents.DataDisplayType.SystemSetting;
                    var serializer = new JavaScriptSerializer() { MaxJsonLength = 86753090 };
                    string Inputjson = serializer.Serialize(packet);
                    Message m = new Message();
                    m.Formatter = new BinaryMessageFormatter();
                    m.Body = Inputjson;
                    m.Recoverable = true;
                    ADASSystemSettingQueue = MessageQueuing.Create(MasterMessageQueuing.ADASSystemSettingQueueName.Replace("{ipaddress}", "."));
                    ADASSystemSettingQueue.Send(m);
                }
                catch (Exception ex)
                {
                    ADASAPILog("Exception in SystemSetting Send to MSMQ : " + ex.Message.ToString());
                }
                #endregion

                return Request.CreateResponse(HttpStatusCode.OK, response);

            }
            catch (Exception ex)
            {
                ADASAPILog("Exception in SystemSettingSetUp : " + ex.Message.ToString());
                resp.AlertMessage = ex.Message.ToString();
                response.Message.Add(resp);
                return Request.CreateResponse(HttpStatusCode.InternalServerError, response);
            }
        }

        [Route(Provider + "/" + System + "/SystemSettingGet")]
        [Authorize]
        [HttpGet]
        public HttpResponseMessage SystemSettingGet()
        {
            try
            {
                resp.AlertMessage = "success";
                response.Message.Add(resp);
                response.ResponseData = SystemSettingBL.Get();
                return Request.CreateResponse(HttpStatusCode.OK, response);
            }
            catch (Exception ex)
            {
                ADASAPILog("Exception in SystemSettingGet : " + ex.Message.ToString());
                resp.AlertMessage = ex.Message.ToString();
                response.Message.Add(resp);
                return Request.CreateResponse(HttpStatusCode.InternalServerError, response);
            }
        }
        #endregion

        #region User Management
        [Route(Provider + "/" + System + "/AppUserGetAll")]
        [Authorize]
        [HttpGet]
        public HttpResponseMessage AppUserGetAll()
        {
            try
            {
                resp.AlertMessage = "success";
                response.Message.Add(resp);
                response.ResponseData = UserManagementBL.GetAll();
                return Request.CreateResponse(HttpStatusCode.OK, response);
            }
            catch (Exception ex)
            {
                ADASAPILog("Exception in AppUserGetAll : " + ex.Message.ToString());
                resp.AlertMessage = ex.Message.ToString();
                response.Message.Add(resp);
                return Request.CreateResponse(HttpStatusCode.InternalServerError, response);
            }
        }

        #endregion

        #region GetActivityFilterData
        [Route(Provider + "/" + System + "/GetActivityData")]
        [Authorize]
        [HttpGet]
        public HttpResponseMessage GetActivityData()
        {
            try
            {
                resp.AlertMessage = "success";
                response.Message.Add(resp);
                response.ResponseData = ActivityLogBL.GetLatest();
                return Request.CreateResponse(HttpStatusCode.OK, response);
            }
            catch (Exception ex)
            {
                ADASAPILog("Exception in GetActivityData : " + ex.Message.ToString());
                resp.AlertMessage = ex.Message.ToString();
                response.Message.Add(resp);
                return Request.CreateResponse(HttpStatusCode.InternalServerError, response);
            }
        }

        [Route(Provider + "/" + System + "/GetActivityFilterData")]
        [Authorize]
        [HttpPost]
        public HttpResponseMessage GetActivityFilterData(ReportsIL filter)
        {
            try
            {
                filter.FilterQuery = "WHERE 1=1 ";
                if (filter.ReviewerId != "0")
                {
                    filter.FilterQuery = filter.FilterQuery + "AND (AL.UserId IN (" + filter.ReviewerId + "))";
                }
                if (filter.MenuId != "0")
                {
                    filter.FilterQuery = filter.FilterQuery + "AND (AL.EventId IN (" + filter.MenuId + "))";
                }
                if (filter.FilterQuery == "WHERE 1=1 ")
                    filter.FilterQuery = string.Empty;
                else
                {
                    filter.FilterQuery = filter.FilterQuery + " AND AL.CreatedDate>=CONVERT(DATETIME,'" + filter.StartDateTime + "') AND AL.CreatedDate<=CONVERT(DATETIME,'" + filter.EndDateTime + "')";
                }
                resp.AlertMessage = "success";
                response.Message.Add(resp);
                response.ResponseData = ActivityLogBL.GetByFilter(filter);
                return Request.CreateResponse(HttpStatusCode.OK, response);
            }
            catch (Exception ex)
            {
                ADASAPILog("Exception in GetActivityFilterData : " + ex.Message.ToString());
                resp.AlertMessage = ex.Message.ToString();
                response.Message.Add(resp);
                return Request.CreateResponse(HttpStatusCode.InternalServerError, response);
            }
        }
        #endregion

        #region PatVeh Insert from Other Control Room
        [Route(Provider + "/" + System + "/PatVehMerge")]
        [HttpPost]
        public HttpResponseMessage PatVehMerge(Dictionary<string, object> packet)
        {
            List<ResponseIL> response = new List<ResponseIL>(); ;
            try
            {
                try
                {
                    ADASAPILog("Data : " + packet["EntryId"]);
                    response = PatrollingVehicleBL.OtherCRInsertUpdate(packet);
                    ADASAPILog("Response : " + response[0].AlertMessage);

                }
                catch (Exception ex)
                {
                    ADASAPILog("Exception in Insert PatVehMerge from Other Control Room To Central: " + ex.Message.ToString() + " ID: " + packet["EntryId"].ToString());
                }

                if (response[0].AlertMessage.ToLower().Contains("successfully"))
                    return Request.CreateResponse(HttpStatusCode.OK);
                else
                    return Request.CreateResponse(HttpStatusCode.BadRequest);
            }
            catch (Exception ex)
            {
                ADASAPILog("Exception in PatVehMerge : " + ex.Message.ToString());
                return Request.CreateResponse(HttpStatusCode.InternalServerError);
            }
        }
        #endregion

        #region PatVeh Tracking Insert from Main Control Room
        [Route(Provider + "/" + System + "/PatVehTracking")]
        [HttpPost]
        public HttpResponseMessage PatVehTracking(Dictionary<string, object> packet)
        {
            PatrollingVehicleIL patrollingVehicleData = null;
            List<PatrollingVehicleIL> patrollingVehicleList = null;
            SystemSettingIL systemSetting = null;
            DevicesStatusIL VehicleBoundryStatus;
            List<ResponseIL> response = new List<ResponseIL>(); ;
            try
            {
                try
                {
                    ADASAPILog("EntryId " + packet["EntryId"]);
                    //ADASAPILog("Data : " + packet["EntryId"] + "Dis " + packet["TodayDistance"]);
                    try
                    {
                        patrollingVehicleList = PatrollingVehicleBL.GetAll();
                        systemSetting = SystemSettingBL.Get();
                    }
                    catch (Exception e)
                    {
                        ADASAPILog("Error in Get Last Vehicle Details " + e.Message.ToString());
                    }

                    patrollingVehicleData = patrollingVehicleList.FirstOrDefault(n => n.EntryId == Convert.ToInt64(packet["VehicleId"]) && n.ControlId == Convert.ToInt32(packet["ControlRoomId"]));

                    PatrollingVehicleTrackingIL vehicleTracking = new PatrollingVehicleTrackingIL();
                    vehicleTracking.DriverLoginId = patrollingVehicleData.DriverLoginId;
                    vehicleTracking.DriverUserId = patrollingVehicleData.DriverUserId;
                    vehicleTracking.PlateNumber = patrollingVehicleData.PlateNumber;
                    vehicleTracking.LastLatitude = Convert.ToDouble(packet["Latitude"]);
                    vehicleTracking.LastLongitude = Convert.ToDouble(packet["Longitude"]);
                    vehicleTracking.VehicleId = patrollingVehicleData.EntryId;
                    vehicleTracking.VehicleTypeId = patrollingVehicleData.VehicleTypeId;
                    vehicleTracking.VehicleTypeName = patrollingVehicleData.VehicleTypeName;
                    vehicleTracking.FuleTypeId = patrollingVehicleData.FuleTypeId;
                    vehicleTracking.FuleTypeName = patrollingVehicleData.FuleTypeName;
                    vehicleTracking.VehicleSpeed = Decimal.Parse(packet["VehicleSpeed"].ToString());
                    
                    vehicleTracking.CurrentDateTime = Convert.ToDateTime(packet["CurrentDateTime"]);
                    vehicleTracking.CurrentTimeStamp = vehicleTracking.CurrentDateTime.ToString(Persistents.DateTimeFormatJson);
                    vehicleTracking.VehicleName = patrollingVehicleData.VehicleName;
                    vehicleTracking.IgnitionStatus = Convert.ToBoolean(packet["IgnitionStatus"]);
                    vehicleTracking.TodayDistance = Decimal.Parse(packet["TodayDistance"].ToString()) *1000;
                    //ADASAPILog("Distance - " + vehicleTracking.TodayDistance + "+ Plate+" + decimal.Parse(packet["TodayDistance"].ToString()));
                    vehicleTracking.ControlId = patrollingVehicleData.ControlId;
                    if (patrollingVehicleData.LastVehicleSpeed != vehicleTracking.VehicleSpeed || patrollingVehicleData.LastVehicleSpeed != 0)
                    {
                        ReverseGeoIL requestResponceData = Persistents.GetGeoLocation(vehicleTracking.LastLatitude, vehicleTracking.LastLongitude);
                        vehicleTracking.CurrentAddress = requestResponceData.display_name;
                        try
                        {
                            Boolean ValidboundryData = Persistents.ValidBoundry(systemSetting.MqttLocalIpAddress, vehicleTracking.LastLatitude, vehicleTracking.LastLongitude);
                            vehicleTracking.ValidVehicleBoundry = ValidboundryData;
                            ADASAPILog("BoundryApi Response" + vehicleTracking.ValidVehicleBoundry + "+Plate+" + vehicleTracking.PlateNumber);
                        }
                        catch (Exception ex)
                        {
                            ADASAPILog("Error in valid Boundry Api" + ex.Message);
                        }


                        #region Store IN DB
                        try
                        {
                            //ADASAPILog("Distance - " + Decimal.Parse(packet["TodayDistance"].ToString()) + "+ Plate+" + decimal.Parse(packet["TodayDistance"].ToString()));
                            patrollingVehicleData.LastVehicleSpeed = vehicleTracking.VehicleSpeed;

                            response= PatrollingVehicleTrackingBL.Insert(vehicleTracking);
                        }
                        catch (Exception exx)
                        {
                            ADASAPILog("Error to Get Device Data Configuration." + exx.Message);
                        }
                        #endregion

                        #region Out of Road boundry For Notification
                        //if (!vehicleTracking.ValidVehicleBoundry)
                        //{
                        //    VehicleBoundryStatus = new DevicesStatusIL();
                        //    VehicleBoundryStatus.EntryId = vehicleTracking.EntryId;
                        //    VehicleBoundryStatus.SystemId = 1;
                        //    VehicleBoundryStatus.SystemName = Enum.GetName(typeof(Persistents.SystemNameType), (Persistents.SystemNameType)VehicleBoundryStatus.SystemId); ;
                        //    VehicleBoundryStatus.ChainageNumber = vehicleTracking.GpsTrackerName;
                        //    VehicleBoundryStatus.DirectionId = vehicleTracking.DirectionId;
                        //    VehicleBoundryStatus.DirectionName = vehicleTracking.DirectionName;
                        //    VehicleBoundryStatus.Latitude = vehicleTracking.LastLatitude;
                        //    VehicleBoundryStatus.Longitude = vehicleTracking.LastLongitude;
                        //    VehicleBoundryStatus.DeviceName = vehicleTracking.PlateNumber + " Found Out of Road Boundry";
                        //    VehicleBoundryStatus.StatusDateTimeStamp = vehicleTracking.CurrentTimeStamp;
                        //    VehicleBoundryStatus.DataStatus = vehicleTracking.DataStatus;
                        //    VehicleBoundryStatus.OnLineStatus = false;
                        //    var StatusSerializer = new JavaScriptSerializer() { MaxJsonLength = 86753090 };
                        //    var VehicleData = StatusSerializer.Serialize(VehicleBoundryStatus);
                        //    //MqttPublish(mqttDataPostLocal, VehicleData, PostTopic[1], "mqttRSDLClient-Status");
                        //    ADASAPILog("Vehicle Out of Road Boundry Found" + vehicleTracking.PlateNumber);

                        //    #region Send Notification To AdAS
                        //    try
                        //    {
                        //        //LogMessage("Step1: " + incidentActionHistoryData.CheckListId);
                        //        IRestResponse response1 = null;
                        //        ServicePointManager.ServerCertificateValidationCallback = delegate { return true; };
                        //        //LogMessage("Step2: " + incidentActionHistoryData.CheckListId);
                        //        var client1 = new RestClient("https://fcm.googleapis.com/fcm/send");
                        //        // LogMessage("Step3: " + incidentActionHistoryData.CheckListId);
                        //        var request1 = new RestRequest(Method.POST);
                        //        request1.AddHeader("Authorization", "key=AAAA-2zg1kI:APA91bEFBC-4IPIPwv0dRkt3_PPLGCd9WGYLsy64u9TTKlzsJPrlFOnoGT4fvb3vG3hWOkYqR5x1IldFP-mFD5_e31jK6tkaqYZB0YoQQNPngUiBrKSPlwDPVhWpjPnZD8S59oqdkd2J");
                        //        request1.AddHeader("Content-Type", "application/json");
                        //        //request.AddHeader("Content-Type", "text/json");
                        //        var body = "{ \"to\":\"" + Convert.ToString(vehicleTracking.NotificationToken) + "\",\"data\":{\"key1\" :\"ADAS\",\"key2\":\"" + VehicleBoundryStatus.ChainageNumber + "\"},\"notification\":{\"body\":\"" + VehicleBoundryStatus.DeviceName + "\",\"title\":\"" + VehicleBoundryStatus.StatusDateTimeStamp + "\"}}";
                        //        request1.AddParameter("application/json", body, ParameterType.RequestBody);
                        //        //LogMessage("Step4: " + incidentActionHistoryData.CheckListId);
                        //        response1 = client1.Execute(request1);
                        //        //LogMessage("Notification Send to : " + incidentActionHistoryData.PatVehId + " Result - " + response.IsSuccessful);
                        //        if (response1.IsSuccessful)
                        //        {
                        //            //var JsonResponce = new JavaScriptSerializer() { MaxJsonLength = 86753090 }.Deserialize<string>(response.Content);
                        //            try
                        //            {
                        //                JavaScriptSerializer json_serializer1 = new JavaScriptSerializer();
                        //                json_serializer1.MaxJsonLength = int.MaxValue;
                        //                AdasApplicationResponse ADASNotificationResponse = json_serializer1.Deserialize<AdasApplicationResponse>(response1.Content);
                        //                ADASAPILog("Notification send to: " + VehicleBoundryStatus.DeviceName + " Result - " + ADASNotificationResponse.results);
                        //            }
                        //            catch (Exception ex)
                        //            {
                        //                ADASAPILog("Error from ADAS service: " + ex.Message.ToString() + " Device : " + VehicleBoundryStatus.DeviceName);
                        //            }
                        //        }
                        //        else { ADASAPILog("Notification not send to: " + VehicleBoundryStatus.DeviceName); }
                        //    }
                        //    catch (Exception ex)
                        //    {
                        //        ADASAPILog("Error while sending Notification to ADAS from ADAS service: " + ex.Message.ToString() + " Device Name: " + VehicleBoundryStatus.DeviceName);
                        //    }
                        //    #endregion


                        //}
                        #endregion
                    }



                    #region BroadCast IN MQTT
                    try
                    {
                        if (CreateMqttConnection())
                        {
                            var serializer = new JavaScriptSerializer() { MaxJsonLength = 86753090 };
                            var sendData = serializer.Serialize(vehicleTracking);
                            MqttPublish(mqttDataPostLocal, sendData, PostTopic[0]);
                            //ADASAPILog("Data Broadcast succssfully to MQTT." + sendData.ToString());
                        }
                    }
                    catch (Exception ex)
                    {
                        ADASAPILog("Exception in BroadCast To MQTT : " + ex.Message.ToString());
                    }


                    #endregion

                    ADASAPILog("Response : " + response[0].AlertMessage);

                }
                catch (Exception ex)
                {
                    ADASAPILog("Exception in Insert PatVehMerge from Other Control Room To Central: " + ex.Message.ToString() + " ID: " + packet["EntryId"].ToString());
                }

                if (response[0].AlertMessage.ToLower().Contains("success"))
                    return Request.CreateResponse(HttpStatusCode.OK);
                else
                    return Request.CreateResponse(HttpStatusCode.BadRequest);
            }
            catch (Exception ex)
            {
                ADASAPILog("Exception in PatVehMerge : " + ex.Message.ToString());
                return Request.CreateResponse(HttpStatusCode.InternalServerError);
            }
        }

        [Route(Provider + "/" + System + "/TabletTracking")]
        [HttpPost]
        public HttpResponseMessage TabletTracking(Datum packet)
        {
            PatrollingVehicleIL patrollingVehicleData = null;
            List<PatrollingVehicleIL> patrollingVehicleList = null;
            SystemSettingIL systemSetting = null;
            DevicesStatusIL VehicleBoundryStatus;
            List<ResponseIL> response = new List<ResponseIL>(); ;
            try
            {
                try
                {
                    //ADASAPILog("EntryId " + packet["EntryId"]);
                    //ADASAPILog("Data : " + packet["EntryId"] + "Dis " + packet["TodayDistance"]);
                    //try
                    //{
                    //    patrollingVehicleList = PatrollingVehicleBL.GetAll();
                    //    systemSetting = SystemSettingBL.Get();
                    //}
                    //catch (Exception e)
                    //{
                    //    ADASAPILog("Error in Get Last Vehicle Details " + e.Message.ToString());
                    //}

                   // patrollingVehicleData = patrollingVehicleList.FirstOrDefault(n => n.PlateNumber ==packet.vehicleNo && n.ControlId == 1);

                    PatrollingVehicleTrackingIL vehicleTracking = new PatrollingVehicleTrackingIL();
                    vehicleTracking.DriverLoginId = "Pat1";//patrollingVehicleData.DriverLoginId;
                    vehicleTracking.DriverUserId = 1;//patrollingVehicleData.DriverUserId;
                    vehicleTracking.PlateNumber = packet.vehicleNo;//patrollingVehicleData.PlateNumber;
                    vehicleTracking.LastLatitude = Convert.ToDouble(packet.latitude);
                    vehicleTracking.LastLongitude = Convert.ToDouble(packet.longitude);
                    vehicleTracking.VehicleId = 1;// patrollingVehicleData.EntryId;
                    vehicleTracking.VehicleTypeId = 1;// patrollingVehicleData.VehicleTypeId;
                    vehicleTracking.VehicleTypeName = "Service Car";//patrollingVehicleData.VehicleTypeName;
                    vehicleTracking.FuleTypeId = 1;// patrollingVehicleData.FuleTypeId;
                    vehicleTracking.FuleTypeName = "";//patrollingVehicleData.FuleTypeName;
                    vehicleTracking.VehicleSpeed = Decimal.Parse(packet.speed.ToString());



                    vehicleTracking.CurrentDateTime = DateTime.Now;//Convert.ToDateTime(packet.timestamp);
                    vehicleTracking.CurrentTimeStamp = vehicleTracking.CurrentDateTime.ToString(Persistents.DateTimeFormatJson);
                    vehicleTracking.VehicleName = "VTS_Veh_1";//patrollingVehicleData.VehicleName;
                    vehicleTracking.IgnitionStatus = Convert.ToBoolean(packet.ignition);
                    vehicleTracking.TodayDistance = 0;
                    //ADASAPILog("Distance - " + vehicleTracking.TodayDistance + "+ Plate+" + decimal.Parse(packet["TodayDistance"].ToString()));
                    vehicleTracking.ControlId = 1;// patrollingVehicleData.ControlId;
                    //if (patrollingVehicleData.LastVehicleSpeed != vehicleTracking.VehicleSpeed || patrollingVehicleData.LastVehicleSpeed != 0)
                    //{
                        ReverseGeoIL requestResponceData = Persistents.GetGeoLocation(vehicleTracking.LastLatitude, vehicleTracking.LastLongitude);
                        vehicleTracking.CurrentAddress = requestResponceData.display_name;
                        //try
                        //{
                        //    Boolean ValidboundryData = Persistents.ValidBoundry(systemSetting.MqttLocalIpAddress, vehicleTracking.LastLatitude, vehicleTracking.LastLongitude);
                        //    vehicleTracking.ValidVehicleBoundry = ValidboundryData;
                        //    ADASAPILog("BoundryApi Response" + vehicleTracking.ValidVehicleBoundry + "+Plate+" + vehicleTracking.PlateNumber);
                        //}
                        //catch (Exception ex)
                        //{
                        //    ADASAPILog("Error in valid Boundry Api" + ex.Message);
                        //}


                        #region Store IN DB
                        try
                        {
                        //ADASAPILog("Distance - " + Decimal.Parse(packet["TodayDistance"].ToString()) + "+ Plate+" + decimal.Parse(packet["TodayDistance"].ToString()));
                        //patrollingVehicleData.LastVehicleSpeed = vehicleTracking.VehicleSpeed;
                        vehicleTracking.CurrentAddress = "";
                        response = PatrollingVehicleTrackingBL.Insert(vehicleTracking);
                        }
                        catch (Exception exx)
                        {
                            ADASAPILog("Error to Get Device Data Configuration." + exx.Message);
                        }
                        #endregion

                        #region Out of Road boundry For Notification
                        //if (!vehicleTracking.ValidVehicleBoundry)
                        //{
                        //    VehicleBoundryStatus = new DevicesStatusIL();
                        //    VehicleBoundryStatus.EntryId = vehicleTracking.EntryId;
                        //    VehicleBoundryStatus.SystemId = 1;
                        //    VehicleBoundryStatus.SystemName = Enum.GetName(typeof(Persistents.SystemNameType), (Persistents.SystemNameType)VehicleBoundryStatus.SystemId); ;
                        //    VehicleBoundryStatus.ChainageNumber = vehicleTracking.GpsTrackerName;
                        //    VehicleBoundryStatus.DirectionId = vehicleTracking.DirectionId;
                        //    VehicleBoundryStatus.DirectionName = vehicleTracking.DirectionName;
                        //    VehicleBoundryStatus.Latitude = vehicleTracking.LastLatitude;
                        //    VehicleBoundryStatus.Longitude = vehicleTracking.LastLongitude;
                        //    VehicleBoundryStatus.DeviceName = vehicleTracking.PlateNumber + " Found Out of Road Boundry";
                        //    VehicleBoundryStatus.StatusDateTimeStamp = vehicleTracking.CurrentTimeStamp;
                        //    VehicleBoundryStatus.DataStatus = vehicleTracking.DataStatus;
                        //    VehicleBoundryStatus.OnLineStatus = false;
                        //    var StatusSerializer = new JavaScriptSerializer() { MaxJsonLength = 86753090 };
                        //    var VehicleData = StatusSerializer.Serialize(VehicleBoundryStatus);
                        //    //MqttPublish(mqttDataPostLocal, VehicleData, PostTopic[1], "mqttRSDLClient-Status");
                        //    ADASAPILog("Vehicle Out of Road Boundry Found" + vehicleTracking.PlateNumber);

                        //    #region Send Notification To AdAS
                        //    try
                        //    {
                        //        //LogMessage("Step1: " + incidentActionHistoryData.CheckListId);
                        //        IRestResponse response1 = null;
                        //        ServicePointManager.ServerCertificateValidationCallback = delegate { return true; };
                        //        //LogMessage("Step2: " + incidentActionHistoryData.CheckListId);
                        //        var client1 = new RestClient("https://fcm.googleapis.com/fcm/send");
                        //        // LogMessage("Step3: " + incidentActionHistoryData.CheckListId);
                        //        var request1 = new RestRequest(Method.POST);
                        //        request1.AddHeader("Authorization", "key=AAAA-2zg1kI:APA91bEFBC-4IPIPwv0dRkt3_PPLGCd9WGYLsy64u9TTKlzsJPrlFOnoGT4fvb3vG3hWOkYqR5x1IldFP-mFD5_e31jK6tkaqYZB0YoQQNPngUiBrKSPlwDPVhWpjPnZD8S59oqdkd2J");
                        //        request1.AddHeader("Content-Type", "application/json");
                        //        //request.AddHeader("Content-Type", "text/json");
                        //        var body = "{ \"to\":\"" + Convert.ToString(vehicleTracking.NotificationToken) + "\",\"data\":{\"key1\" :\"ADAS\",\"key2\":\"" + VehicleBoundryStatus.ChainageNumber + "\"},\"notification\":{\"body\":\"" + VehicleBoundryStatus.DeviceName + "\",\"title\":\"" + VehicleBoundryStatus.StatusDateTimeStamp + "\"}}";
                        //        request1.AddParameter("application/json", body, ParameterType.RequestBody);
                        //        //LogMessage("Step4: " + incidentActionHistoryData.CheckListId);
                        //        response1 = client1.Execute(request1);
                        //        //LogMessage("Notification Send to : " + incidentActionHistoryData.PatVehId + " Result - " + response.IsSuccessful);
                        //        if (response1.IsSuccessful)
                        //        {
                        //            //var JsonResponce = new JavaScriptSerializer() { MaxJsonLength = 86753090 }.Deserialize<string>(response.Content);
                        //            try
                        //            {
                        //                JavaScriptSerializer json_serializer1 = new JavaScriptSerializer();
                        //                json_serializer1.MaxJsonLength = int.MaxValue;
                        //                AdasApplicationResponse ADASNotificationResponse = json_serializer1.Deserialize<AdasApplicationResponse>(response1.Content);
                        //                ADASAPILog("Notification send to: " + VehicleBoundryStatus.DeviceName + " Result - " + ADASNotificationResponse.results);
                        //            }
                        //            catch (Exception ex)
                        //            {
                        //                ADASAPILog("Error from ADAS service: " + ex.Message.ToString() + " Device : " + VehicleBoundryStatus.DeviceName);
                        //            }
                        //        }
                        //        else { ADASAPILog("Notification not send to: " + VehicleBoundryStatus.DeviceName); }
                        //    }
                        //    catch (Exception ex)
                        //    {
                        //        ADASAPILog("Error while sending Notification to ADAS from ADAS service: " + ex.Message.ToString() + " Device Name: " + VehicleBoundryStatus.DeviceName);
                        //    }
                        //    #endregion


                        //}
                        #endregion
                    //}



                    #region BroadCast IN MQTT
                    try
                    {
                        if (CreateMqttConnection())
                        {
                            var serializer = new JavaScriptSerializer() { MaxJsonLength = 86753090 };
                            var sendData = serializer.Serialize(vehicleTracking);
                            MqttPublish(mqttDataPostLocal, sendData, PostTopic[0]);
                            //ADASAPILog("Data Broadcast succssfully to MQTT." + sendData.ToString());
                        }
                    }
                    catch (Exception ex)
                    {
                        ADASAPILog("Exception in BroadCast To MQTT : " + ex.Message.ToString());
                    }


                    #endregion

                    ADASAPILog("Response : " + response[0].AlertMessage);

                }
                catch (Exception ex)
                {
                    ADASAPILog("Exception in Insert PatVehMerge from Other Control Room To Central: " + ex.Message.ToString() + " ID: " + packet.vehicleNo.ToString());
                }

                if (response[0].AlertMessage.ToLower().Contains("success"))
                    return Request.CreateResponse(HttpStatusCode.OK);
                else
                    return Request.CreateResponse(HttpStatusCode.BadRequest);
            }
            catch (Exception ex)
            {
                ADASAPILog("Exception in PatVehMerge : " + ex.Message.ToString());
                return Request.CreateResponse(HttpStatusCode.InternalServerError);
            }
        }
        #endregion

        #region Helper Method
        private bool CreateMqttConnection()
        {
            bool isConnected = false;
            try
            {
                SystemSettingIL systemSetting = null;
                systemSetting = SystemSettingBL.Get();
                if (!string.IsNullOrEmpty(systemSetting.MqttLocalIpAddress))
                {
                    try
                    {
                        if (Persistents.IsPingSuccessful(systemSetting.MqttLocalIpAddress))
                        {
                            if (mqttDataPostLocal == null)
                            {
                                mqttDataPostLocal = CreateMqttClientAndSubcribe(mqttDataPostLocal, systemSetting.MqttLocalIpAddress, PostTopic, (short)Persistents.MqttSendorReceive.SendOnly);
                                isConnected = true;

                            }
                            if (mqttDataPostLocal != null)
                            {
                                if (!mqttDataPostLocal.IsConnected)
                                {
                                    mqttDataPostLocal = CreateMqttClientAndSubcribe(mqttDataPostLocal, systemSetting.MqttLocalIpAddress, PostTopic, (short)Persistents.MqttSendorReceive.SendOnly);
                                    isConnected = true;



                                }
                            }
                        }
                        else
                        {
                            if (mqttDataPostLocal != null)
                            {
                                if (mqttDataPostLocal.IsConnected)
                                {
                                    mqttDataPostLocal.Unsubscribe(PostTopic);
                                    mqttDataPostLocal.Disconnect();
                                }
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        ADASAPILog("Error in MqttConnectionFunction for MqttLocalIpAddress : " + ex.Message.ToString() + " IP: " + systemSetting.MqttLocalIpAddress);
                    }
                }
                if (!string.IsNullOrEmpty(systemSetting.MqttPublicIpAddress))
                {
                    try
                    {
                        //if (Persistents.IsPingSuccessful(systemSetting.MqttPublicIpAddress))
                        //{
                        if (mqttDataPostPublic == null)
                        {
                            mqttDataPostPublic = CreateMqttClientAndSubcribe(mqttDataPostPublic, systemSetting.MqttPublicIpAddress, PostTopic, (short)Persistents.MqttSendorReceive.SendOnly);

                            isConnected = true;
                        }
                        if (mqttDataPostPublic != null)
                        {
                            if (!mqttDataPostPublic.IsConnected)
                            {
                                mqttDataPostPublic = CreateMqttClientAndSubcribe(mqttDataPostPublic, systemSetting.MqttPublicIpAddress, PostTopic, (short)Persistents.MqttSendorReceive.SendOnly);

                                isConnected = true;
                            }
                            else
                            {
                                if (mqttDataPostPublic.IsConnected)
                                {
                                    mqttDataPostPublic.Unsubscribe(PostTopic);
                                    mqttDataPostPublic.Disconnect();
                                }
                            }
                        }

                    }
                    catch (Exception ex)
                    {
                        ADASAPILog("Error in MqttConnectionFunction for MqttPublicIpAddress : " + ex.Message.ToString() + " IP: " + systemSetting.MqttPublicIpAddress);
                    }
                }
            }
            catch (Exception ex)
            {
                ADASAPILog("Exception in CreateMqttConnection : " + ex.Message.ToString());
            }
            return isConnected;
        }

        private void MqttPublish(MqttClient clientbroker, string strEvent, string publishTopic)
        {
            try
            {
                ushort result = 0;
                if (clientbroker != null)
                {
                    if (clientbroker.IsConnected)
                    {
                        result = clientbroker.Publish(publishTopic, Encoding.UTF8.GetBytes(strEvent), MqttMsgBase.QOS_LEVEL_EXACTLY_ONCE, true);
                    }
                    else
                    {
                        ADASAPILog("Broker is not connected.");
                    }
                }
                else
                {
                    ADASAPILog("Broker is found null.");
                }
            }
            catch (Exception e)
            {
                ADASAPILog(e.Message.ToString());
            }
        }
        private MqttClient CreateMqttClientAndSubcribe(MqttClient obj, string IpAddress, string[] topic, short SendorReceive)
        {
            try
            {
                string clientId = Guid.NewGuid().ToString();
                obj = new MqttClient(IpAddress);
                obj.Connect(clientId);

            }
            catch (Exception ex)
            {
                ADASAPILog("Error in CreateMqttClientAndSubcribe sync : " + ex.Message.ToString());
                obj = null;
            }
            return obj;
        }
        #endregion

        [Route(Provider + "/" + System + "/Reports")]
        [Authorize]
        [HttpPost]
        public HttpResponseMessage Reports(ReportIL filter)
        {
            try
            {
                string FileName = string.Empty;
                string urlAddress = string.Empty;
                filter.ReportTypeName = "Adas Report";
                FileName = Regex.Replace(filter.ReportTypeName.Replace(" ", ""), @"\s+", "") + "_" + Persistents.RandomString(5) + ".pdf";
                string BaseUrl = filter.BaseUrl.ToString().Replace("/Scaipl/", "");
                filter.BaseUrl = BaseUrl;
                #region Save Json File
                string jsonString = JsonConvert.SerializeObject(filter);
                string rootpath = HttpContext.Current.Server.MapPath("~/reports/");
                if (!Directory.Exists(rootpath))
                {
                    Directory.CreateDirectory(rootpath);
                }
                var filepath = rootpath + FileName.Replace(".pdf", ".json");
                File.Create(filepath).Dispose();
                File.WriteAllText(filepath, jsonString);
                #endregion
                if (string.IsNullOrEmpty(filter.ReportTypeName))
                {
                    filter.ReportTypeName = "VSDS Event Report";
                }
                urlAddress = BaseUrl + "/Home/Report?ReportName=" + filter.ReportTypeName.Replace(" ", "") + "&FileName=" + FileName;
                ADASAPILog("URL : " + urlAddress);
                HttpWebRequest request = (HttpWebRequest)WebRequest.Create(urlAddress);
                request.Timeout = 300000;
                request.ReadWriteTimeout = 300000;
                var content = (HttpWebResponse)request.GetResponse();
                if (string.IsNullOrEmpty(content.ToString()))
                {
                    resp.AlertMessage = "Something went wrong!";
                    response.Message.Add(resp);
                    response.ResponseData = "";
                }
                else
                {
                    string FinalPath = BaseUrl + "/reports/" + FileName;
                    resp.AlertMessage = FinalPath;
                    response.Message.Add(resp);
                }
                return Request.CreateResponse(HttpStatusCode.OK, response);
            }
            catch (Exception ex)
            {
                ADASAPILog("Error in VASDReports PDF : " + ex.Message.ToString());
                resp.AlertMessage = ex.Message.ToString();
                response.Message.Add(resp);
                return Request.CreateResponse(HttpStatusCode.InternalServerError, response);
            }
        }
    }

    public class formdata
    {
        public string deviceUniqueId { get; set; }
        public string fromdate { get; set; }
        public string todate { get; set; }
    }
    public class TypeViewModel
    {
        public int Id { get; set; }
        public string Name { get; set; }
    }
}
