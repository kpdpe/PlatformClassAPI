using Amazon.Lambda.Core;
using Mysqlx.Crud;
using Org.BouncyCastle.Asn1.IsisMtt.X509;
using Org.BouncyCastle.Asn1.Ocsp;
using Org.BouncyCastle.Asn1.X509;
using ScanPay.Account.Model;
using ScanPay.Class.Model;
using ScanPay.DataModel.Model;
using ScanPay.Notification.Model;
using ScanPay.Organization.Model;
using ScanPay.PromoCode.Model;
using ScanPay.QRCode.Model;
using ScanPay.Store.Model;
using ScanPay.Subscription.Model;
using ScanPay.Transportation.Model;
using ScanPay.Utility.Model;
using ServiceStack;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using static ScanPay.Utility.Model.ResponseStatusException;

namespace ScanPay.ClassServices
{
    public class ClassManager : ChannelService
    {
        protected string _classID = "";

        protected ClassManager()
          : base()
        {
        }

        public ClassManager(string accountID, ILambdaContext context)
         : base(context)
        {
            _accountID = accountID;
        }

        public ClassManager(string accountID, string classID, ILambdaContext context)
            : base(context)
        {
            _classID = classID;
            _accountID = accountID;
        }

        public async Task<List<ActiveClass>> GetAvailableCapacityAsync(List<SignupClass> signupClasses, ILambdaContext context)
        {
            List<ActiveClass> activeClasses = new List<ActiveClass>();

            if (FormatValue.NotNull(signupClasses))
            {
                foreach (var signupClass in signupClasses)
                {
                    ActiveClass activeClass = await ClassOperation.GetActiveClassAsync(signupClass.ClassID, signupClass.Date.Value, context);
                    if (FormatValue.NotNull(activeClass))
                    {
                        activeClasses.Add(activeClass);
                    }
                    else
                    {
                        // no active class found, so create a new one
                        activeClass = await ClassOperation.AddActiveClassAsync(signupClass.ClassID, signupClass.Date.Value, context);
                        if (FormatValue.NotNull(activeClass))
                        {
                            activeClasses.Add(activeClass);
                        }
                    }
                }
            }

            return activeClasses;
        }

        public string FindConfigurePromoCode(SignupClass signupClass)
        {
            string promoCode = "";

            if(FormatValue.NotNull(signupClass))
            {
                List<DataFieldItem> dataFieldItems = signupClass.AdditionalInfo;
                if (FormatValue.NotNull(dataFieldItems))
                {
                    foreach (var dataFieldItem in dataFieldItems)
                    {
                        if (DataFieldType.StringToType(dataFieldItem.Type) == DataFieldType.Type.List)
                        {
                            if (FormatValue.NotEmptyValue(dataFieldItem.DataExtType))
                            {
                                if(FormatValue.IsEqual(dataFieldItem.DataExtType, DataFieldType.TypeToString(DataFieldType.Type.PromotionCode)))
                                {
                                    promoCode = dataFieldItem.DataExt;
                                    break;
                                }
                            }
                        }
                    }
                }
            }

            return promoCode;
        }

        protected async Task<AppliedPromoCode> GetAppliedPromoCodeAsync(SignupClass signupClass, string promoCode)
        {
            AppliedPromoCode appliedPromoCode = null;

            try 
            {
                DataModel.Model.Class thisClass = await ClassOperation.GetClassAsync(signupClass.AccountID, signupClass.ClassID, _context);
                if (FormatValue.NotNull(thisClass))
                {
                    CategoryItem categoryItem = new CategoryItem()
                    {
                        CategoryID = signupClass.ClassID,
                        Price = thisClass.Price,
                        Quantity = signupClass.Quantity,              
                    };
                    List<CategoryItem> categoryItems = new List<CategoryItem>() { categoryItem };

                    PromoCodeEvaluator evaluator = new PromoCodeEvaluator(signupClass.AccountID, promoCode, _context);
                    ComputeDiscountResponse computeResponse = await evaluator.ComputeAsync(PromoCodeCategory.CategoryToString(PromoCodeCategory.Category.Class), categoryItems, thisClass.Price);
                    if(FormatValue.NotNull(computeResponse))
                    {
                        appliedPromoCode = new AppliedPromoCode()
                        {
                            PromoCode = promoCode,
                            DiscountCategoryItems = computeResponse.DiscountCategoryItems,
                            DiscountAmount = computeResponse.DiscountAmount,
                            Category = PromoCodeCategory.CategoryToString(PromoCodeCategory.Category.Class)
                        };
                    }
                }
            }
            catch (Exception ex) when (ex is not ResponseStatusException)
            {
                Logger.Error($"ClassAPI::GetAppliedPromoCode", ex, _context);
                throw;
            }
            return appliedPromoCode;
        }

        public async Task<SignupOrder> CheckoutAsync(
            List<SignupClass> signupClasses,
            List<AppliedPromoCode> appliedPromoCodes,
            string email,
            string payerAccountID,
            string notes,
            decimal taxAmount = 0)
        {
            SignupOrder signupOrder = null;

            try
            {
                if (signupClasses == null || signupClasses.Count == 0)
                    throw ResponseStatusFactory.BadRequest("At least one scheduled class is required.");
                foreach (var signup in signupClasses)
                {
                    if (signup == null || FormatValue.EmptyValue(signup.ClassID) || !signup.Date.HasValue || signup.Quantity <= 0)
                        throw ResponseStatusFactory.BadRequest("Each signup requires a class, scheduled date, and positive quantity.");
                }

                string orderID = FormatValue.NewID();
                var orderItemIDs = new List<string>();
                decimal totalOrderCost = 0;
                decimal totalDiscount = 0;

                foreach (SignupClass signupClass in signupClasses)
                {
                    ClassDb dbClass = await DbCRUD<ClassDb>.ReadConsistentAsync(signupClass.ClassID, _context);
                    if (dbClass == null || dbClass.AccountID != _accountID)
                        throw ResponseStatusFactory.BadRequest("The selected class is unavailable for this organization.");

                    decimal priceAfterDiscount = dbClass.Price;
                    decimal itemDiscountAmount = 0;

                    DiscountCategoryItem discountedItem = null;
                    string promoCode = null;

                    Tuple<string, DiscountCategoryItem> tplDiscountedItem =
                        PromoCodeOperation.FindDiscountedItem(signupClass.ClassID, appliedPromoCodes);

                    if (FormatValue.NotNull(tplDiscountedItem))
                    {
                        promoCode = tplDiscountedItem.Item1;
                        discountedItem = tplDiscountedItem.Item2;

                        priceAfterDiscount = discountedItem.DiscountPrice;

                        if (priceAfterDiscount < 0)
                            priceAfterDiscount = 0;

                        itemDiscountAmount = discountedItem.DiscountAmount;
                    }

                    string activeClassID = signupClass.ClassID;

                    DateTime signupDateUtc = signupClass.Date.Value.ToUniversalTime();

                    ActiveClass activeClass =
                        await ClassOperation.GetActiveClassAsync(signupClass.ClassID, signupDateUtc, _context);

                    if (FormatValue.NotNull(activeClass))
                    {
                        activeClassID = activeClass.ActiveClassID;
                    }
                    else
                    {
                        activeClass =
                            await ClassOperation.AddActiveClassAsync(signupClass.ClassID, signupDateUtc, _context);

                        if (FormatValue.NotNull(activeClass))
                        {
                            activeClassID = activeClass.ActiveClassID;
                        }
                        else
                        {
                            LogError(
                                "ClassManager::CheckoutAsync",
                                $"Failed to create active class for classID: {signupClass.ClassID}");

                            throw ResponseStatusFactory.Failed("Unable to create the selected class session. Please retry checkout.");
                        }
                    }

                    if (FormatValue.EmptyValue(activeClassID) || !activeClass.DateTime.HasValue ||
                        activeClass.ClassID != signupClass.ClassID || activeClass.DateTime.Value.Date != signupDateUtc.Date)
                        throw ResponseStatusFactory.Failed("The selected class session has an invalid schedule.");

                    string orderItemID = FormatValue.NewID();

                    SignupOrderItemDb orderItemDb = new SignupOrderItemDb()
                    {
                        SignupOrderItemID = orderItemID,
                        Amount = priceAfterDiscount * signupClass.Quantity,
                        Description = dbClass.Description,
                        Name = dbClass.Name,
                        Price = priceAfterDiscount,
                        Quantity = signupClass.Quantity,
                        ClassID = signupClass.ClassID,
                        ClassDate = signupDateUtc,
                        ActiveClassDate = activeClass.DateTime,
                        OrderID = orderID,
                        Notes = FormatValue.EmptyValue(activeClassID)
                            ? $"Failed to create an active class for classID:{signupClass.ClassID} on date: {signupClass.Date}"
                            : "",
                        AppName = GetAliasApp(_context),
                        Runway = GetAlias(_context),
                        PromoDiscount = discountedItem,
                        Email = email,
                        PayerAccountID = payerAccountID,
                        ActiveClassID = activeClassID,
                        AdditionalInfo = signupClass.AdditionalInfo,
                    };

                    // Only set PromoCode when it has a valid value.
                    // Do NOT assign null because PocoDynamo may serialize it
                    // as DynamoDB NULL, which breaks PromoCode-index.
                    if (FormatValue.NotEmptyValue(promoCode))
                    {
                        orderItemDb.PromoCode = promoCode.Trim();
                    }

                    await DbCRUD<SignupOrderItemDb>.CreateAsync(orderItemDb, _context);
                    orderItemIDs.Add(orderItemID);

                    totalOrderCost += orderItemDb.Amount;
                    totalDiscount += itemDiscountAmount;
                }

                SignupOrderDb signupOrderDb = new SignupOrderDb()
                {
                    Email = email,
                    SignupOrderID = orderID,
                    SignupOrderItemIDs = orderItemIDs,
                    PayeeAccountID = _accountID,
                    PayerAccountID = payerAccountID,
                    CreateDate = DateTime.UtcNow,
                    TotalAmount = totalOrderCost + taxAmount,
                    TaxAmount = taxAmount,
                    AppName = GetAliasApp(_context),
                    Runway = GetAlias(_context),
                    DiscountAmount = totalDiscount,
                    AppliedPromoCodes = appliedPromoCodes,
                    OrderNumber = await ClassOperation.GenerateOrderNumberAsync(orderID, _context),
                    Notes = notes
                };

                await DbCRUD<SignupOrderDb>.CreateAsync(signupOrderDb, _context);

                signupOrder = ClassOperation.SignupOrderFromDb(signupOrderDb, _context);

                await ClassOperation.RefreshOrderItemsCacheAsync(orderID, _context, false);
            }
            catch (Exception ex) when (ex is not ResponseStatusException)
            {
                Logger.Error("ClassAPI::Checkout", ex, _context);
                throw;
            }

            return signupOrder;
        }

        public async Task<GetSignupOrderInfoResponse> GetOrderInfoAsync(string orderID, ILambdaContext context, bool useCache = true)
        {
            GetSignupOrderInfoResponse getOrderInfo = null;

            try
            {
                if (useCache)
                {
                    getOrderInfo = MemcachedStore.Get<GetSignupOrderInfoResponse>(
                        MemcachedStore.GetCacheKey(MemcachedStore.CLASS_ORDER_INFO_RESPONSE_FORMAT_KEY, orderID), context);
                }

                if (FormatValue.IsNull(getOrderInfo))
                {
                    SignupOrderDb orderDb = await DbCRUD<SignupOrderDb>.ReadAsync(orderID, context);
                    if (FormatValue.NotNull(orderDb))
                    {
                        // generate order number
                        string orderNumber = await ClassOperation.GenerateOrderNumberAsync(orderDb.SignupOrderID, context);

                        // update the order number so no need to constantly inquiry dbase
                        await DbCRUD<SignupOrderDb>.UpdateAsync(orderID, context, put: () => new SignupOrderDb
                        {
                            OrderNumber = orderNumber,
                            LastUpdate = DefaultValue.UtcNow()
                        });

                        List<SignedupClassItem> signedupClassItems = new List<SignedupClassItem>();

                        // create a list of signedup class items
                        List<SignupOrderItem> orderItems = await ClassOperation.GetOrderItemsAsync(orderID, context);
                        foreach (SignupOrderItem orderItem in orderItems)
                        {
                            SignedupClassItem signedupItem = new SignedupClassItem()
                            {
                                SignupOrderItemID = orderItem.SignupOrderItemID,
                                Quantity = orderItem.Quantity,
                                ClassID = orderItem.ClassID,
                                Price = orderItem.Price,
                                Notes = orderItem.Notes,
                                Admissions = orderItem.Admissions,
                                ActiveClassID = orderItem.ActiveClassID,
                                PromoCode = orderItem.PromoCode,
                                PromoDiscount = orderItem.PromoDiscount,
                                Class = await ClassOperation.GetClassAsync(orderDb.PayeeAccountID, orderItem.ClassID, context),
                                ActiveClassDate = orderItem.ActiveClassDate,
                                AdditionalInfo = orderItem.AdditionalInfo,
                            };
                            signedupClassItems.Add(signedupItem);
                        }

                        SignupOrder signupOrder = ClassOperation.SignupOrderFromDb(orderDb, context);
                        getOrderInfo = new GetSignupOrderInfoResponse()
                        {
                            Order = signupOrder,
                            OwnerID = orderDb.PayeeAccountID,
                            Owner = await BaseAccount.GetOrganizationNameAsync(orderDb.PayeeAccountID, context),
                            IntakeRules = await QRCodeOperation.GetIntakeRulesAsync(orderDb.PayeeAccountID, context),
                            SmallLogoPath = await QRCodeOperation.GetIntakeLogoPathAsync(orderDb.PayeeAccountID, context),
                            Items = signedupClassItems,
                            Notes = orderDb.Notes,
                        };

                        if (useCache)
                        {
                            MemcachedStore.AddOrUpdate<GetSignupOrderInfoResponse>(
                                MemcachedStore.GetCacheKey(MemcachedStore.CLASS_ORDER_INFO_RESPONSE_FORMAT_KEY, orderID), getOrderInfo, context);
                        }
                    }
                }
            }
            catch (Exception ex) when (ex is not ResponseStatusException)
            {
                Logger.Error($"ClassAPI::GetOrderInfo", ex, context);
                throw;
            }

            return getOrderInfo;
        }

        public async Task RefreshSignupOrderCacheAsync(string orderID, ILambdaContext context, bool checkCacheExists = true)
        {
            GetSignupOrderInfoResponse orderInfo = null;

            if (FormatValue.NotEmptyValue(orderID))
            {
                if (checkCacheExists)
                {
                    orderInfo = MemcachedStore.Get<GetSignupOrderInfoResponse>(
                        MemcachedStore.GetCacheKey(MemcachedStore.CLASS_ORDER_INFO_RESPONSE_FORMAT_KEY, orderID), context);
                }

                if (FormatValue.NotNull(orderInfo) || (!checkCacheExists))
                {
                    // cache exists, refresh it
                    orderInfo = await GetOrderInfoAsync(orderID, context, false);

                    if (FormatValue.NotNull(orderInfo))
                    {
                        MemcachedStore.AddOrUpdate<GetSignupOrderInfoResponse>(MemcachedStore.GetCacheKey(
                            MemcachedStore.CLASS_ORDER_INFO_RESPONSE_FORMAT_KEY, orderID), orderInfo, context);
                    }
                }
            }
        }

        public async Task<SignupOrder> GetOrderAsync(string accountID, string orderID)
        {
            SignupOrder order = null;
            try
            {
                List<SignupOrder> orders = await ClassOperation.GetOrdersAsync(accountID, StatusStateType.StatusToString(StatusStateType.Type.All), _context);

                if (FormatValue.NotNull(orders))
                {
                    order = orders.Find(item => FormatValue.IsEqual(item.SignupOrderID, orderID));
                }

            }
            catch (Exception ex) when (ex is not ResponseStatusException)
            {
                Logger.Error($"ClassManager::GetOrder", ex, _context);
                throw;
            }
            return order;
        }

        public async Task UpdateOrderAsync(string accountID, string orderID, SignupOrder updateOrder)
        {
            try
            {
                // support for cancelling an order
                SignupOrderDb dbOrder = await DbCRUD<SignupOrderDb>.ReadAsync(orderID, _context);
                if (FormatValue.NotNull(dbOrder))
                {
                    await DbCRUD<SignupOrderDb>.UpdateAsync(orderID, _context, put: () => new SignupOrderDb
                    {
                        StatusState = updateOrder.StatusState,
                        Notes = updateOrder.Notes,
                        LastUpdate = DefaultValue.UtcNow(),
                        AppliedPromoCodes = FormatValue.NotNull(updateOrder.AppliedPromoCodes) ? updateOrder.AppliedPromoCodes : dbOrder.AppliedPromoCodes,
                        DiscountAmount = updateOrder.DiscountAmount > 0 ? updateOrder.DiscountAmount : dbOrder.DiscountAmount,
                        TaxAmount = updateOrder.TaxAmount > 0 ? updateOrder.TaxAmount : dbOrder.TaxAmount,
                        TotalAmount = updateOrder.TotalAmount > 0 ? updateOrder.TotalAmount : dbOrder.TotalAmount,
                        Email = FormatValue.NotEmptyValue(updateOrder.Email) ? updateOrder.Email : dbOrder.Email,
                        PayerAccountID = FormatValue.NotEmptyValue(updateOrder.PayerAccountID) ? updateOrder.PayerAccountID : dbOrder.PayerAccountID
                    });

                    await RefreshSignupOrderCacheAsync(orderID, _context, false);
                }
            }
            catch (Exception ex) when (ex is not ResponseStatusException)
            {
                Logger.Error($"ClassManager::UpdateOrder", ex, _context);
                throw;
            }
        }

        public async Task<ClassScheduleResponse> GetClassScheduleAsync(string classID, DateTime dtClass)
        {
            ClassScheduleResponse response = new ClassScheduleResponse
            {
                Schedule = new List<DateTime>(),
                Occurrences = new List<string>()
            };

            try
            {
                if (FormatValue.EmptyValue(classID))
                {
                    return response;
                }

                List<DateTime> scheduleDays = await ClassOperation.GetClassScheduleAsync(classID, dtClass, _context)
                    ?? new List<DateTime>();

                List<string> occurrences = scheduleDays
                    .Select(scheduleDay =>
                    {
                        DateTime utcDate = scheduleDay.Kind == DateTimeKind.Utc
                            ? scheduleDay
                            : scheduleDay.ToUniversalTime();

                        return utcDate.ToString("yyyy-MM-dd HH:mm");
                    })
                    .ToList();

                response.Schedule = scheduleDays;
                response.Occurrences = occurrences;
            }
            catch (Exception ex) when (ex is not ResponseStatusException)
            {
                Logger.Error($"ClassManager::GetClassScheduleAsync", ex, _context);
                throw;
            }

            return response;
        }

        public async Task<string> CreateClassAsync(DataModel.Model.Class classItem, string createdByUserID = null)
        {
            string classID = "";

            try
            {
                await SubscriptionOperation.CheckSubscriptionAsync(_accountID, GetChannelType(), _context);

                classID = await ClassOperation.CreateClassAsync(_accountID, classItem, _context, createdByUserID);

                await SubscriptionOperation.ClaimAddOnItemAsync(_accountID, GetChannelType(), _context);
            }
            catch (Exception ex) when (ex is not ResponseStatusException)
            {
                Logger.Error($"ClassManager::CreateClassAsync", ex, _context);
                throw;
            }

            return classID;
        }

        protected override string GetChannelType()
        {
            return ChannelType.TypeToString(ChannelType.Type.Class);
        }

        protected async Task<Dictionary<string, object>> ServiceUnconfirmPickupTokensAsync(PickupSchedule pickupSchedule, string provider)
        {
            Dictionary<string, object> htblEmailTokens = new Dictionary<string, object>();

            try
            {
                if (FormatValue.NotNull(pickupSchedule))
                {
                    string pickupScheduleUrl = FormatValue.PickupScheduleUrl(pickupSchedule.OrganizationID, _classID, pickupSchedule.ActiveClassID, _context);

                    htblEmailTokens = new Dictionary<string, object>()
                    {
                        {ContentToken.TypeToToken(ContentToken.Type.Date), DateTime.Now.ToString("MM/dd/yyyy")},
                        {ContentToken.TypeToToken(ContentToken.Type.Organization), FormatValue.NotEmptyValue(pickupSchedule.OrganizationName) ? pickupSchedule.OrganizationName : await OrganizationOperation.GetOrganizationDisplayNameAsync(pickupSchedule.OrganizationID, _context) },
                        {ContentToken.TypeToToken(ContentToken.Type.OrganizationLogoImageUrl), FormatValue.NotEmptyValue(pickupSchedule.OrganizationID) ? await OrganizationOperation.GetOrganizationLogoUrlAsync(pickupSchedule.OrganizationID, _context) : ""},
                        {ContentToken.TypeToToken(ContentToken.Type.TransportationProvider), provider},
                        {ContentToken.TypeToToken(ContentToken.Type.ClassName), pickupSchedule.ClassName },
                        {ContentToken.TypeToToken(ContentToken.Type.ClassDate), FormatValue.Date(pickupSchedule.ClassDate)},
                        {ContentToken.TypeToToken(ContentToken.Type.PickupScheduleUrl), pickupScheduleUrl },
                    };
                }
            }
            catch (Exception ex) when (ex is not ResponseStatusException)
            {
                Logger.Error($"PayClass::NotifyTransportationServiceTokensAsync", ex, _context);
                throw;
            }

            return htblEmailTokens;
        }


        protected async Task NotifyServiceUnconfirmPickupAsync(string toEmail, PickupSchedule pickupSchedule, string provider)
        {
            try
            {
                if (FormatValue.NotNull(pickupSchedule))
                {
                    Dictionary<string, object> tokens = await ServiceUnconfirmPickupTokensAsync(pickupSchedule, provider);
                    if (FormatValue.NotNull(tokens))
                    {
                        string subject = $"Action Required – Unconfirmed Pickup Requests for {pickupSchedule.ClassName} on {FormatValue.Date(pickupSchedule.ClassDate)}";
                        MessageContent emailContent = new MessageContent()
                        {
                            Subject = subject,
                            TemplateName = MessageTemplate.NameToString(MessageTemplate.Name.NotifyServiceUnconfirmPickup),
                            TokenKeyValues = tokens
                        };

                        // send email
                        if (FormatValue.NotEmptyValue(toEmail))
                        {
                            await NotificationOperation.SendEmailAsync(FromEmail.NameToString(FromEmail.Name.NoReply), toEmail, emailContent, null, true, _context);
                        }
                    }
                }
            }
            catch (Exception ex) when (ex is not ResponseStatusException)
            {
                Logger.Error($"ClassManager::NotifyServiceUnconfirmPickupAsync", ex, _context);
                throw;
            }
        }

        protected async Task<Dictionary<string, object>> UnconfirmPickupTokensAsync(PickupSchedule pickupSchedule, string provider)
        {
            Dictionary<string, object> htblEmailTokens = new Dictionary<string, object>();

            try
            {
                if (FormatValue.NotNull(pickupSchedule))
                {
                    string pickupScheduleUrl = FormatValue.PickupScheduleUrl(pickupSchedule.OrganizationID, _classID, pickupSchedule.ActiveClassID, _context);

                    htblEmailTokens = new Dictionary<string, object>()
                    {
                        {ContentToken.TypeToToken(ContentToken.Type.Date), DateTime.Now.ToString("MM/dd/yyyy")},
                        {ContentToken.TypeToToken(ContentToken.Type.Organization), FormatValue.NotEmptyValue(pickupSchedule.OrganizationName) ? pickupSchedule.OrganizationName : await OrganizationOperation.GetOrganizationDisplayNameAsync(pickupSchedule.OrganizationID, _context) },
                        {ContentToken.TypeToToken(ContentToken.Type.OrganizationLogoImageUrl), FormatValue.NotEmptyValue(pickupSchedule.OrganizationID) ? await OrganizationOperation.GetOrganizationLogoUrlAsync(pickupSchedule.OrganizationID, _context) : ""},
                        {ContentToken.TypeToToken(ContentToken.Type.TransportationProvider), provider},
                        {ContentToken.TypeToToken(ContentToken.Type.ClassName), pickupSchedule.ClassName },
                        {ContentToken.TypeToToken(ContentToken.Type.ClassDate), FormatValue.Date(pickupSchedule.ClassDate)},
                        {ContentToken.TypeToToken(ContentToken.Type.PickupScheduleUrl), pickupScheduleUrl },
                    };
                }
            }
            catch (Exception ex) when (ex is not ResponseStatusException)
            {
                Logger.Error($"PayClass::NotifyTransportationServiceTokensAsync", ex, _context);
                throw;
            }

            return htblEmailTokens;
        }


        protected async Task NotifyUnconfirmPickupAsync(string toEmail, PickupSchedule pickupSchedule, string provider)
        {
            try
            {
                if (FormatValue.NotNull(pickupSchedule))
                {
                    Dictionary<string, object> tokens = await UnconfirmPickupTokensAsync(pickupSchedule, provider);
                    if (FormatValue.NotNull(tokens))
                    {
                        string subject = $"Pending Pickup Confirmations – {pickupSchedule.ClassName} on {FormatValue.Date(pickupSchedule.ClassDate)}";
                        MessageContent emailContent = new MessageContent()
                        {
                            Subject = subject,
                            TemplateName = MessageTemplate.NameToString(MessageTemplate.Name.NotifyUnconfirmPickup),
                            TokenKeyValues = tokens
                        };

                        // send email
                        if (FormatValue.NotEmptyValue(toEmail))
                        {
                            await NotificationOperation.SendEmailAsync(FromEmail.NameToString(FromEmail.Name.NoReply), toEmail, emailContent, null, true, _context);
                        }
                    }
                }
            }
            catch (Exception ex) when (ex is not ResponseStatusException)
            {
                Logger.Error($"ClassManager::NotifyUnconfirmPickupAsync", ex, _context);
                throw;
            }
        }

        protected bool NeedToNotify(ActiveClass activeClass)
        {
            bool needToNotify = false;

            if (FormatValue.NotNull(activeClass))
            {
                // this will use the notification offset to determine if we need to notify transportation service
                // if offset is negative, it is before the class time
                DateTime notificationDateTime =
                    (activeClass.DateTime ?? throw ResponseStatusFactory.BadRequest("Class DateTime is required"))
                    .AddMinutes(activeClass.TransportationNotificationOffset);

                if (DateTime.UtcNow >= notificationDateTime)
                {
                    needToNotify = true;
                }
            }

            return needToNotify;
        }

        public async Task NotifyTransportationIfNeededAsync(ActiveClass activeClass)
        {
            try
            {
                if (NeedToNotify(activeClass))
                {
                    PickupSchedule schedule = await TransportationOperation.GetPickupScheduleAsync(_accountID, activeClass.ActiveClassID, _context);
                    if (FormatValue.NotNull(schedule))
                    {
                        // check pick status - notify only if there is an unconfirmed pickup
                        bool needNotify = schedule.Pickups.Exists(item => FormatValue.IsEqual(item.StatusState, StatusStateType.StatusToString(StatusStateType.Type.Unconfirm)));
                        if (needNotify)
                        {
                            // distill unconfirmed pickups only
                            List<Pickup> unconfirmPickups = schedule.Pickups.Where(x => x.StatusState == StatusStateType.StatusToString(StatusStateType.Type.Unconfirm)).ToList();

                            // transportation services for unconfirmed pickups
                            List<string> transportationServiceIDs = new List<string>();
                            foreach (var unconfirmPickup in unconfirmPickups)
                            {
                                if (FormatValue.NotEmptyValue(unconfirmPickup.TransportationServiceID))
                                {
                                    if (transportationServiceIDs.Count == 0)
                                    {
                                        transportationServiceIDs.Add(unconfirmPickup.TransportationServiceID);
                                    }
                                    else if (!transportationServiceIDs.Exists(item => FormatValue.IsEqual(item, unconfirmPickup.TransportationServiceID)))
                                    {
                                        transportationServiceIDs.Add(unconfirmPickup.TransportationServiceID);
                                    }
                                }
                            }

                            // notify each transportation service
                            foreach (var transportationServiceID in transportationServiceIDs)
                            {
                                TransportationService transportationService = await TransportationOperation.GetTransportationServiceAsync(_accountID, transportationServiceID, _context);
                                if (FormatValue.NotNull(transportationService))
                                {
                                    string emailTo = transportationService.ContactInfo.Email;
                                    if (FormatValue.NotEmptyValue(emailTo))
                                    {
                                        // send email to transportation service
                                        await NotifyServiceUnconfirmPickupAsync(emailTo, schedule, transportationService.Company);
                                    }
                                }
                            }

                            // notify admin/staff
                            DataModel.Model.Class dbClass = await ClassOperation.GetClassAsync(_accountID, activeClass.ClassID, _context);
                            if (FormatValue.NotNull(dbClass))
                            {
                                string adminEmail = "";
                                if (FormatValue.NotEmptyValue(dbClass.StaffID))
                                {
                                    OrganizationStaff staff = await OrganizationOperation.GetStaffAsync(_accountID, dbClass.StaffID, _context);
                                    if (FormatValue.NotNull(staff))
                                    {
                                        adminEmail = staff.Email;
                                    }
                                }
                                else
                                {
                                    OrganizationProfile profile = await OrganizationOperation.GetProfileAsync(_accountID, _context);
                                    if (FormatValue.NotNull(profile))
                                    {
                                        adminEmail = profile.Email;
                                    }
                                }

                                if (FormatValue.NotEmptyValue(adminEmail))
                                {
                                    // send email to admin/staff
                                    await NotifyUnconfirmPickupAsync(adminEmail, schedule, "");
                                }
                            }
                        }
                    }
                }
            }
            catch (Exception ex) when (ex is not ResponseStatusException)
            {
                Logger.Error($"ClassManager::NotifyTransportationIfNeededAsync", ex, _context);
                throw;
            }
        }
        public async Task<List<ActiveClass>> GetEnrolledSessionsAsync(string classID, ILambdaContext context)
        {
            List<ActiveClass> activeClasses = new List<ActiveClass>();

            if (FormatValue.NotEmptyValue(classID))
            {
                List<ActiveClass> existingActiveClasses = await ClassOperation.GetActiveClassesAsync(classID, context);
                if (FormatValue.NotNull(existingActiveClasses))
                {
                    foreach (var activeClass in existingActiveClasses)
                    {
                        // return class sessions that have attendees enrolled 
                        if (activeClass.AvailableCapacity < activeClass.MaxCapacity)
                        {
                            // get the selected class
                            activeClasses.Add(activeClass);
                        }
                    }
                }

            }

            return activeClasses;
        }
        public async Task UpdateClassAsync(string classID, DataModel.Model.Class classItem)
        {
            try 
            { 
                await ClassOperation.UpdateClassAsync(_accountID, classID, classItem, _context);

                ClassDb dbClass = await DbCRUD<ClassDb>.ReadAsync(classID, _context);
                if (FormatValue.NotNull(dbClass))
                {
                    bool requirePickup = classItem.RequireTransportationService !=
                        dbClass.RequireTransportationService ? classItem.RequireTransportationService : dbClass.RequireTransportationService;

                    if (!requirePickup)
                    {
                        List<DataField> dataFields = await DataOperation.GetDataFieldsAsync(classID, _context);
                        if (FormatValue.NotNull(dataFields))
                        {
                            foreach (var dataField in dataFields)
                            {
                                if (FormatValue.IsEqual(dataField.PrivateID, DataField.PID_PICKUP_REQUIRE) ||
#if false
                                    FormatValue.IsEqual(dataField.PrivateID, DataField.PID_PICKUP_TIME) ||
                                    FormatValue.IsEqual(dataField.PrivateID, DataField.PID_PICKUP_LOCATION) ||
#endif
                                    FormatValue.IsEqual(dataField.PrivateID, DataField.PID_PICKUP_CONTACT_PERSON) ||
                                    FormatValue.IsEqual(dataField.PrivateID, DataField.PID_PICKUP_CONTACT_EMAIL) ||
                                    FormatValue.IsEqual(dataField.PrivateID, DataField.PID_PICKUP_CONTACT_PHONE))
                                {
                                    await DataOperation.RemoveDataFieldAsync(classID, dataField.DataFieldID, _context);
                                }
                            }
                            await DataOperation.RefreshDataFieldCacheAsync(classID, _context, false);
                        }
                    }
                }
            }
            catch (Exception ex) when (ex is not ResponseStatusException)
            {
                Logger.Error($"ClassManager::UpdateClassAsync", ex, _context);
                throw;
            }
        }

        public async Task<ClassPromoCodeUsageResponse> GetPromoCodeUsageAsync(string promoCode)
        {
            ClassPromoCodeUsageResponse promoCodeUsageResponse = null;

            if (FormatValue.NotEmptyValue(promoCode)) 
            {
                List<SignupOrderItem> signupOrderItems = await ClassOperation.GetOrderItemsByPromoCodeAsync(promoCode, _context);
                if (FormatValue.NotNull(signupOrderItems))
                {
                    long totalAttendees = 0;
                    decimal totalDiscount = 0;
                    foreach (var signupItem in signupOrderItems)
                    {
                        totalAttendees += signupItem.Quantity;
                        if (FormatValue.NotNull(signupItem.PromoDiscount))
                        {
                            totalDiscount += signupItem.PromoDiscount.DiscountAmount * signupItem.Quantity;
                        }
                    }
                    promoCodeUsageResponse = new ClassPromoCodeUsageResponse()
                    {
                        OrganizationID = _accountID,
                        PromoCode = promoCode,
                        Signups = signupOrderItems,
                        TotalAttendees = totalAttendees,
                        TotalDiscount = totalDiscount
                    };
                }
            }

            return promoCodeUsageResponse;
        }
    }
}
