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
using System.Threading.Tasks;
using static ScanPay.Utility.Model.ResponseStatusException;

// Assembly attribute to enable the Lambda function's JSON input to be converted into a .NET class.
[assembly: LambdaSerializer(typeof(Amazon.Lambda.Serialization.Json.JsonSerializer))]

namespace ScanPay.Lambda.GetEnrolledSessions
{
    public class Function : BaseLambdaClient
    {
        private const string OperationName = "GetEnrolledSessions::FunctionHandler";

        public async Task<object> FunctionHandler(JObject request, ILambdaContext context)
        {
            return await ProxyExecApiAsync<GetEnrolledSessionsRequest, object>(
                context: context,
                operation: OperationName,
                request: request,
                action: async normalizedRequest =>
                {
                    if (FormatValue.EmptyValue(normalizedRequest.ClassID))
                    {
                        throw ResponseStatusFactory.BadRequest($"Class ID is required.");
                    }
                    List<DataModel.Model.ActiveClass> activeClasses = new List<DataModel.Model.ActiveClass>();
                    ClassManager manager = new ClassManager(normalizedRequest.AccountID, context);
                    return await manager.GetEnrolledSessionsAsync(normalizedRequest.ClassID, context);
                },
                correlationID: GetCorrelationID(request, context),
                serviceName: "ClassAPI",
                dataFactory: () => new Dictionary<string, string>
                {
                    ["component"] = "GetEnrolledSessions",
                    ["lambda_request_id"] = context?.AwsRequestId ?? "",
                    ["operation"] = OperationName,
                });
        }
    }
}
