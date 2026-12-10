using Newtonsoft.Json;
using ScanPay.Utility.Model;

namespace ScanPay.Lambda.SendCompleteOrderEmail
{
    /// <summary>
    /// GIVE-2980: request for POST /organization/{organizationId}/classes/orders/send-complete-order-email.
    /// AccountID is the organization's owning account (PayeeAccountID — the same
    /// value the GET orders route supplies); OrganizationID comes from the path.
    /// </summary>
    public class SendCompleteOrderEmailRequest : LambdaRequest
    {
        [JsonProperty("account_id")]
        public string AccountID { get; set; } = DefaultValue.EMPTY_STRING;

        [JsonProperty("organization_id")]
        public string OrganizationID { get; set; } = DefaultValue.EMPTY_STRING;

        [JsonProperty("correlation_id")]
        public string CorrelationID { get; set; } = DefaultValue.EMPTY_STRING;
    }
}
