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

namespace ScanPay.Lambda.GetPromoCodeUsage
{
    public class Function : BaseLambdaClient
    {
        private const string OperationName = "GetPromoCodeUsage::FunctionHandler";

        public async Task<object> FunctionHandler(JObject request, ILambdaContext context)
        {
            return await ProxyExecApiAsync<ClassPromoCodeUsageRequest, object>(
                context: context,
                operation: OperationName,
                request: request,
                action: async normalizedRequest =>
                {
                    if (FormatValue.EmptyValue(normalizedRequest.OrganizationID))
                    {
                        throw ResponseStatusFactory.BadRequest($"OrganizationID is required. Please provide OrganizationID in the request.");
                    }

                    if (FormatValue.EmptyValue(normalizedRequest.PromoCode))
                    {
                        throw ResponseStatusFactory.BadRequest($"Promo code is required.");
                    }

                    ClassManager manager = new ClassManager(normalizedRequest.OrganizationID, context);
                    return await manager.GetPromoCodeUsageAsync(PromoCodePath.Decode(normalizedRequest.PromoCode));
                },
                correlationID: GetCorrelationID(request, context),
                serviceName: "ClassAPI",
                dataFactory: () => new Dictionary<string, string>
                {
                    ["component"] = "GetPromoCodeUsage",
                    ["lambda_request_id"] = context?.AwsRequestId ?? "",
                    ["operation"] = OperationName,
                });
        }

    }
}
