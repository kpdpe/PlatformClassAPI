using Amazon.Lambda.Core;
using Amazon.SimpleEmailV2.Model;
using Newtonsoft.Json;
using ScanPay.Class.Model;
using ScanPay.ClassServices;
using ScanPay.DataModel.Model;
using ScanPay.Utility.Model;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

// Assembly attribute to enable the Lambda function's JSON input to be converted into a .NET class.
[assembly: LambdaSerializer(typeof(Amazon.Lambda.Serialization.Json.JsonSerializer))]

namespace ScanPay.Lambda.GetSignupOrders
{
    public class Function : BaseLambdaClient
    {
        private const string OperationName = "GetSignupOrders::FunctionHandler";

        public async Task<List<SignupOrder>> FunctionHandler(GetSignupOrdersRequest request, ILambdaContext context)
        {
            return await ExecApiAsync(
                context: context,
                correlationID: request?.CorrelationID ?? FormatValue.NewID(),
                request: request,
                operation: OperationName,
                action: async () =>
                {
                    List<SignupOrder> orders = null;
                    if (FormatValue.NotEmptyValue(request.AccountID))
                    {
                        orders = await ClassOperation.GetOrdersAsync(request.AccountID, request.StatusState, context);
                    }
                    else
                    {
                        throw new Exception("Account ID is required to get orders.");
                    }
                    return orders;
                },
                accountID: request?.AccountID ?? "",
                serviceName: "ClassAPI",
                dataFactory: () => new Dictionary<string, string>
                {
                    ["component"] = "GetSignupOrders",
                    ["lambda_request_id"] = context?.AwsRequestId ?? "",
                    ["operation"] = OperationName,
                    ["account_id"] = request?.AccountID ?? "",
                });
        }
    }
}
