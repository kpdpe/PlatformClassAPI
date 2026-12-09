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

namespace ScanPay.Lambda.GetSignupOrder
{
    public class Function : BaseLambdaClient
    {
        private const string OperationName = "GetSignupOrder::FunctionHandler";

        public async Task<object> FunctionHandler(JObject request, ILambdaContext context)
        {
            return await ProxyExecApiAsync<GetSignupOrderRequest, object>(
                context: context,
                operation: OperationName,
                request: request,
                action: async normalizedRequest =>
                {
                    if (FormatValue.EmptyValue(normalizedRequest.AccountID))
                    {
                        throw ResponseStatusFactory.BadRequest($"Account ID is required.");
                    }

                    if (FormatValue.EmptyValue(normalizedRequest.OrderID))
                    {
                        throw ResponseStatusFactory.BadRequest($"Order ID is required.");
                    }

                    ClassManager manager = new ClassManager(normalizedRequest.AccountID, context);
                    return await manager.GetOrderAsync(normalizedRequest.AccountID, normalizedRequest.OrderID);
                },
                correlationID: GetCorrelationID(request, context),
                serviceName: "ClassAPI",
                dataFactory: () => new Dictionary<string, string>
                {
                    ["component"] = "GetSignupOrder",
                    ["lambda_request_id"] = context?.AwsRequestId ?? "",
                    ["operation"] = OperationName,
                });
        }
    }
}
