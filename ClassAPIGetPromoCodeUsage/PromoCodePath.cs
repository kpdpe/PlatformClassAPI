using System;

namespace ScanPay.Lambda.GetPromoCodeUsage
{
    internal static class PromoCodePath
    {
        public static string Decode(string value)
        {
            // This endpoint receives the promo code from a URL path segment.
            // Decode once; unlike form decoding, a literal '+' must remain '+'.
            return Uri.UnescapeDataString(value);
        }
    }
}