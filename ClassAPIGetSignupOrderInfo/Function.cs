using Amazon.Lambda.Core;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using ScanPay.Class.Model;
using ScanPay.ClassServices;
using ScanPay.Utility.Model;
using ScanPay.DataModel.Model;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using static ScanPay.Utility.Model.ResponseStatusException;

// Assembly attribute to enable the Lambda function's JSON input to be converted into a .NET class.
[assembly: LambdaSerializer(typeof(Amazon.Lambda.Serialization.Json.JsonSerializer))]

namespace ScanPay.Lambda.GetSignupOrderInfo
{
    public class Function : BaseLambdaClient
    {
        private const string OperationName = "GetSignupOrderInfo::FunctionHandler";

        public async Task<object> FunctionHandler(JObject request, ILambdaContext context)
        {
            return await ProxyExecApiAsync<GetSignupOrderInfoRequest, object>(
                context: context,
                operation: OperationName,
                request: request,
                action: async normalizedRequest =>
                {

                    if (FormatValue.EmptyValue(normalizedRequest.OrderID))
                    {
                        throw ResponseStatusFactory.BadRequest($"Account ID is required.");
                    }
                    ClassManager manager = new ClassManager("", context);
                    return await manager.GetOrderInfoAsync(normalizedRequest.OrderID, context);
                },
                correlationID: GetCorrelationID(request, context),
                serviceName: "ClassAPI",
                dataFactory: () => new Dictionary<string, string>
                {
                    ["component"] = "GetSignupOrderInfo",
                    ["lambda_request_id"] = context?.AwsRequestId ?? "",
                    ["operation"] = OperationName,
                });
        }
    }
}
