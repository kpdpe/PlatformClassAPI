using Amazon.Lambda.Core;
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

namespace ScanPay.Lambda.GetClasses
{
    public class Function : BaseLambdaClient
    {
        private const string OperationName = "GetClasses::FunctionHandler";

        public async Task<object> FunctionHandler(JObject request, ILambdaContext context)
        {
            return await ProxyExecApiAsync<GetClassesRequest, object>(
                context: context,
                operation: OperationName,
                request: request,
                action: async normalizedRequest =>
                {
                    normalizedRequest = LambdaRequestHydrator.ApplyProxyFallbacks(
                        request,
                        normalizedRequest,
                        new Dictionary<string, string[]>
                        {
                            ["AccountID"] = new[] { "organization-id" },
                            ["CampaignID"] = new[] { "campaign-id" },
                            ["Query"] = new[] { "query" },
                            ["Limit"] = new[] { "limit" },
                            ["DisplayOnly"] = new[] { "display-only" },
                        });

                    if (FormatValue.EmptyValue(normalizedRequest.AccountID))
                        throw ResponseStatusFactory.BadRequest("Account ID is required.");

                    var accountID = normalizedRequest.AccountID;

                    var classes = await ClassOperation.GetClassesAsync(accountID, context)
                                  ?? new List<DataModel.Model.Class>();

                    if (FormatValue.NotEmptyValue(normalizedRequest.Query))
                    {
                        classes = classes
                            .Where(c => FormatValue.QueryMatch(
                                normalizedRequest.Query,
                                c.Name,
                                c.Slug,
                                c.Code))
                            .ToList();
                    }

                    var limit = Math.Clamp(normalizedRequest.Limit <= 0 ? 25 : normalizedRequest.Limit, 1, 100);
                    classes = classes.Take(limit).ToList();

                    return classes;
                },
                correlationID: GetCorrelationID(request, context),
                serviceName: "ClassAPI",
                dataFactory: () => new Dictionary<string, string>
                {
                    ["component"] = "GetClasses",
                    ["lambda_request_id"] = context?.AwsRequestId ?? "",
                    ["operation"] = OperationName,
                });
        }
    }
}
