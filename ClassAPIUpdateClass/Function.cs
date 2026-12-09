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
using System.Linq;
using System.Threading.Tasks;
using static ScanPay.Utility.Model.ResponseStatusException;

// Assembly attribute to enable the Lambda function's JSON input to be converted into a .NET class.
[assembly: LambdaSerializer(typeof(Amazon.Lambda.Serialization.Json.JsonSerializer))]

namespace ScanPay.Lambda.UpdateClass
{
    public class Function : BaseLambdaClient
    {
        private const string OperationName = "UpdateClass::FunctionHandler";

        public async Task<object> FunctionHandler(JObject request, ILambdaContext context)
        {
            return await ProxyExecApiAsync<UpdateClassRequest, object>(
                context: context,
                operation: OperationName,
                request: request,
                action: async normalizedRequest =>
                {
                    if (FormatValue.EmptyValue(normalizedRequest.ClassID))
                    {
                        throw ResponseStatusFactory.BadRequest($"Class ID is required.");
                    }

                    string accountID = FormatValue.NotEmptyValue(normalizedRequest.OwnerAccountID) ? normalizedRequest.OwnerAccountID : normalizedRequest.AccountID;
                    if (FormatValue.EmptyValue(accountID))
                    {
                        throw ResponseStatusFactory.BadRequest($"Account ID is required.");
                    }


                    ClassManager classManager = new ClassManager(accountID, normalizedRequest.ClassID, context);
                    await classManager.UpdateClassAsync(normalizedRequest.ClassID, normalizedRequest.Class);
                    return LambdaResponseFactory.Success<LambdaResponse>("Class is updated successfully.");
                },
                correlationID: GetCorrelationID(request, context),
                serviceName: "ClassAPI",
                dataFactory: () => new Dictionary<string, string>
                {
                    ["component"] = "UpdateClass",
                    ["lambda_request_id"] = context?.AwsRequestId ?? "",
                    ["operation"] = OperationName,
                });
        }
    }
}
