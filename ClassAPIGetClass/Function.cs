using Amazon.Lambda.Core;
using Newtonsoft.Json.Linq;
using ScanPay.Class.Model;
using ScanPay.Utility.Model;
using ScanPay.DataModel.Model;
using System.Collections.Generic;
using System.Threading.Tasks;
using static ScanPay.Utility.Model.ResponseStatusException;

// Assembly attribute to enable the Lambda function's JSON input to be converted into a .NET class.
[assembly: LambdaSerializer(typeof(Amazon.Lambda.Serialization.Json.JsonSerializer))]

namespace ScanPay.Lambda.GetClass
{
    public class Function : BaseLambdaClient
    {
        private const string OperationName = "GetClass::FunctionHandler";

        public async Task<object> FunctionHandler(JObject request, ILambdaContext context)
        {
            return await ProxyExecApiAsync<GetClassRequest, DataModel.Model.Class>(
                context: context,
                operation: OperationName,
                request: request,
                action: async normalizedRequest =>
                {
                    ValidateRequest(normalizedRequest);

                    string classID = await ClassOperation.ConvertToClassGuidAsync(
                        normalizedRequest.AccountID,
                        normalizedRequest.ClassID,
                        context);

                    if (FormatValue.EmptyValue(classID))
                    {
                        throw ResponseStatusFactory.BadRequest("Invalid ClassID.");
                    }

                    return await ClassOperation.GetClassAsync(
                        normalizedRequest.AccountID,
                        classID,
                        context);
                },
                correlationID: GetCorrelationID(request, context),
                accountID: "",
                serviceName: "ClassAPI",
                dataFactory: () => new Dictionary<string, string>
                {
                    ["component"] = "GetClass",
                    ["lambda_request_id"] = context?.AwsRequestId ?? "",
                    ["operation"] = OperationName,
                });
        }

        private static void ValidateRequest(GetClassRequest request)
        {
            if (FormatValue.EmptyValue(request?.AccountID))
            {
                throw ResponseStatusFactory.BadRequest("AccountID is required to get class details.");
            }

            if (FormatValue.EmptyValue(request.ClassID))
            {
                throw ResponseStatusFactory.BadRequest("ClassID is required to get class details.");
            }
        }
    }
}
