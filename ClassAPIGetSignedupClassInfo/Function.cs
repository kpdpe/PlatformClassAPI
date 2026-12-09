using Amazon.Lambda.Core;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Org.BouncyCastle.Asn1.IsisMtt.X509;
using Org.BouncyCastle.Asn1.Ocsp;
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

namespace ScanPay.Lambda.GetSignedupClassInfo
{
    public class Function : BaseLambdaClient
    {
        private const string OperationName = "GetSignedupClassInfo::FunctionHandler";
        
        public async Task<object> FunctionHandler(JObject request, ILambdaContext context)
        {
            return await ProxyExecApiAsync<GetSignedupClassInfoRequest, object>(
                context: context,
                operation: OperationName,
                request: request,
                action: async normalizedRequest =>
                {
                    Admission admission = null;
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
                        throw ResponseStatusFactory.BadRequest($"Invalid Signedup Class - {normalizedRequest.SignedupAdmissionID} encountered!");
                    }

                    // fetch ot from db
                    SignupOrderItemDb dbOrderItem = await DbCRUD<SignupOrderItemDb>.ReadAsync(orderItemID, context);
                    if (FormatValue.NotNull(dbOrderItem))
                    {
                        Dictionary<long, Admission> dictTickets = dbOrderItem.Admissions;
                        admission = dictTickets[numberOf - 1];
                    }
                    return admission;
                },
                correlationID: GetCorrelationID(request, context),
                serviceName: "ClassAPI",
                dataFactory: () => new Dictionary<string, string>
                {
                    ["component"] = "GetSignedupClassInfo",
                    ["lambda_request_id"] = context?.AwsRequestId ?? "",
                    ["operation"] = OperationName,
                });
        }        
    }
}
