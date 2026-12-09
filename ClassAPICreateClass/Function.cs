using Amazon.Lambda.Core;
using Microsoft.AspNetCore.Identity.Data;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using ScanPay.Class.Model;
using ScanPay.ClassServices;
using ScanPay.Utility.Model;
using ScanPay.DataModel.Model;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using static ScanPay.Utility.Model.ResponseStatusException;

// Assembly attribute to enable the Lambda function's JSON input to be converted into a .NET class.
[assembly: LambdaSerializer(typeof(Amazon.Lambda.Serialization.Json.JsonSerializer))]

namespace ScanPay.Lambda.CreateClass
{
    public class Function : BaseLambdaClient
    {
        private const string OperationName = "CreateClass::FunctionHandler";

        public async Task<object> FunctionHandler(JObject request, ILambdaContext context)
        {
            return await ProxyExecApiAsync<CreateClassRequest, object>(
                context: context,
                operation: OperationName,
                request: request,
                action: async normalizedRequest =>
                {
                    if (FormatValue.EmptyValue(normalizedRequest.AccountID))
                    {
                        throw ResponseStatusFactory.BadRequest($"Account ID is required.");
                    }

                    string classID = "";
                    string accountID = FormatValue.NotEmptyValue(normalizedRequest.OwnerAccountID) ? normalizedRequest.OwnerAccountID : normalizedRequest.AccountID;
                        ClassManager manager = new ClassManager(accountID, context);
                        classID = await manager.CreateClassAsync(normalizedRequest.Class, normalizedRequest.AccountID);
                    return classID;
                },
                correlationID: GetCorrelationID(request, context),
                serviceName: "ClassAPI",
                dataFactory: () => new Dictionary<string, string>
                {
                    ["component"] = "CreateClass",
                    ["lambda_request_id"] = context?.AwsRequestId ?? "",
                    ["operation"] = OperationName,
                });
        }
    }
}
