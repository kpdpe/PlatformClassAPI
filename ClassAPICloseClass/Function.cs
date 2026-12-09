using Amazon.Lambda.CloudWatchLogsEvents;
using Amazon.Lambda.Core;
using Org.BouncyCastle.Asn1.Ocsp;
using ScanPay.Class.Model;
using ScanPay.ClassServices;
using ScanPay.DataModel.Model;
using ScanPay.QRCode.Model;
using ScanPay.Utility.Model;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

// Assembly attribute to enable the Lambda function's JSON input to be converted into a .NET class.
[assembly: LambdaSerializer(typeof(Amazon.Lambda.Serialization.Json.JsonSerializer))]

namespace ScanPay.Lambda.CloseClass
{
    public class Function : BaseLambdaClient
    {
        private const string OperationName = "CloseClass::FunctionHandler";

        public async Task<LambdaResponse> FunctionHandler(CloudWatchLogsEvent cloudWatchLogsEvent, ILambdaContext context)
        {
            return await ExecApiAsync(
                context: context,
                correlationID: FormatValue.NewID(),
                request: null,
                operation: OperationName,
                action: async () =>
                {
                    // close all running classes 
                    List<DataModel.Model.Class> classes = await ClassOperation.GetClassesByStatusAsync(StatusStateType.StatusToString(StatusStateType.Type.Created), context);
                    if (FormatValue.NotNull(classes) && classes.Count > 0)
                    {
                        foreach (var thisClass in classes)
                        {
                            await ClassOperation.CloseClassAsync(thisClass, context);
                        }
                    }

                    // close all active classes
                    List<ActiveClass> activeClasses = await ClassOperation.GetActiveClassesByStatusAsync(StatusStateType.StatusToString(StatusStateType.Type.Created), context);
                    if (FormatValue.NotNull(activeClasses) && activeClasses.Count > 0)
                    {
                        foreach (var thisActiveClass in activeClasses)
                        {
                            await ClassOperation.CloseActiveClassAsync(thisActiveClass, context);
                        }
                    }

                    // after closing expired active classes, check if there is any remaining active classes rquires transportation notification
                    List<ActiveClass> remainingActiveClasses = await ClassOperation.GetActiveClassesByStatusAsync(StatusStateType.StatusToString(StatusStateType.Type.Created), context);
                    if (FormatValue.NotNull(activeClasses) && activeClasses.Count > 0)
                    {
                        foreach (var thisActiveClass in remainingActiveClasses)
                        {
                            // before class date time, if the notification offset is negative, it means we need to notify admin/staff for unconfirmed pickup requests before class start
                            if (thisActiveClass.TransportationNotificationOffset < 0)
                            {
                                string accountID = thisActiveClass.AccountID;
                                if (FormatValue.EmptyValue(accountID))
                                {
                                    ClassDb dbClass = await DbCRUD<ClassDb>.ReadAsync(thisActiveClass.ClassID, context);
                                    if (FormatValue.NotNull(dbClass))
                                    {
                                        accountID = dbClass.AccountID;
                                    }
                                }

                                ClassManager classManager = new ClassManager(accountID, thisActiveClass.ClassID, context);
                                await classManager.NotifyTransportationIfNeededAsync(thisActiveClass);
                            }
                        }
                    }

                    return LambdaResponseFactory.Success<LambdaResponse>();
                },
                accountID: "",
                serviceName: "ClassAPI",
                dataFactory: () => new Dictionary<string, string>
                {
                    ["component"] = "CloseClass",
                    ["lambda_request_id"] = context?.AwsRequestId ?? "",
                    ["operation"] = OperationName,
                });
        }
    }
}
