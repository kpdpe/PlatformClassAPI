using Amazon.Lambda.Core;
using Microsoft.AspNetCore.Identity.Data;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using ScanPay.Class.Model;
using ScanPay.ClassServices;
using ScanPay.DataModel.Model;
using ScanPay.Utility.Model;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using static ScanPay.Utility.Model.ResponseStatusException;

// Assembly attribute to enable the Lambda function's JSON input to be converted into a .NET class.
[assembly: LambdaSerializer(typeof(Amazon.Lambda.Serialization.Json.JsonSerializer))]

namespace ScanPay.Lambda.UpdateSignedupClassInfo
{
    public class Function : BaseLambdaClient
    {
        private const string OperationName = "UpdateSignedupClassInfo::FunctionHandler";

        public async Task<object> FunctionHandler(JObject request, ILambdaContext context)
        {
            return await ProxyExecApiAsync<UpdateSignedupClassInfoRequest, object>(
                context: context,
                operation: OperationName,
                request: request,
                action: async normalizedRequest =>
                {
                    string orderItemID = "";
                    long numberOf = 0;

                    // parse orderitemid and sequence_no 
                    string[] parts = normalizedRequest.SignedupAdmissionID.Split('_');

                    if (FormatValue.NotNull(parts))
                    {
                        if (parts.Length >= 2)
                        {
                            if (FormatValue.NotEmptyValue(parts[0]))
                            {
                                orderItemID = parts[0];
                            }

                            if (FormatValue.NotEmptyValue(parts[1]))
                            {
                                string sequenceNum = parts[1];
                                if (!long.TryParse(sequenceNum, out numberOf))
                                {
                                    throw ResponseStatusFactory.BadRequest("Invalid sequence number encountered!");
                                }
                            }
                        }
                    }

                    if (FormatValue.EmptyValue(orderItemID) || numberOf == 0)
                    {
                        throw ResponseStatusFactory.BadRequest($"Invalid AdmissionID - {normalizedRequest.SignedupAdmissionID} encountered!");
                    }

                    // fetch ot from db
                    SignupOrderItemDb dbOrderItem = await DbCRUD<SignupOrderItemDb>.ReadAsync(orderItemID, context);
                    if (FormatValue.NotNull(dbOrderItem))
                    {
                        long index = numberOf - 1; // since numberOf is 1-based, we need to convert it to 0-based index
                                                   //!TODO: add check for organization and its staff for updating ticket status
                        Dictionary<long, Admission> dictAdmissions = dbOrderItem.Admissions;
                        if (FormatValue.NotNull(dictAdmissions[index]))
                        {
                            dictAdmissions[index].SignupStatus = normalizedRequest.ClassStatus;
                            dictAdmissions[index].LastUpdated = DateTime.UtcNow;
                            dictAdmissions[index].UpdatedByAccountID = normalizedRequest.AccountID;  //!TODO: when member concept is in place, it could be staff member account id

                            // update the database
                            dbOrderItem.Admissions = dictAdmissions;
                            await DbCRUD<SignupOrderItemDb>.UpdateAsync(orderItemID, context, put: () => dbOrderItem);
                        }
                    }
                    else
                    {
                        throw ResponseStatusFactory.BadRequest($"Invalid AdmissionID - {normalizedRequest.SignedupAdmissionID} encountered!");
                    }

                    return LambdaResponseFactory.Success<LambdaResponse>();
                },
                correlationID: GetCorrelationID(request, context),
                serviceName: "ClassAPI",
                dataFactory: () => new Dictionary<string, string>
                {
                    ["component"] = "UpdateSignedupClassInfo",
                    ["lambda_request_id"] = context?.AwsRequestId ?? "",
                    ["operation"] = OperationName,
                });
        }
    }
}
