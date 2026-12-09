using Amazon.Lambda.Core;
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

namespace ScanPay.Lambda.SendCompleteOrderEmail
{
    public class Function : BaseLambdaClient
    {
        private const string OperationName = "SendCompleteOrderEmail::FunctionHandler";

        public async Task<object> FunctionHandler(JObject request, ILambdaContext context)
        {
            return await ProxyExecApiAsync<SendCompleteOrderEmailRequest, object>(
                context: context,
                operation: OperationName,
                request: request,
                action: async normalizedRequest =>
                {
                    if (FormatValue.EmptyValue(normalizedRequest.AccountID))
                    {
                        throw ResponseStatusFactory.BadRequest($"Account ID is required.");
                    }

                    if (FormatValue.EmptyValue(normalizedRequest.OrganizationID))
                    {
                        throw ResponseStatusFactory.BadRequest($"Organization ID is required.");
                    }

                    // GIVE-2980: the send logic (due orders, availability, one
                    // reminder per person) lives in the shared library.
                    CompleteOrderEmailResult result = await ClassOperation.SendCompleteOrderEmailsAsync(
                        normalizedRequest.AccountID, normalizedRequest.OrganizationID, context);
                    return result;
                },
                correlationID: GetCorrelationID(request, context),
                serviceName: "ClassAPI",
                dataFactory: () => new Dictionary<string, string>
                {
                    ["component"] = "SendCompleteOrderEmail",
                    ["lambda_request_id"] = context?.AwsRequestId ?? "",
                    ["operation"] = OperationName,
                });
        }
    }
}
