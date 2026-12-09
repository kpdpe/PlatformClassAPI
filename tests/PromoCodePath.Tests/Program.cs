using System;
using ScanPay.Lambda.GetPromoCodeUsage;

var cases = new (string Input, string Expected)[]
{
    ("type%203", "type 3"),
    ("type 3", "type 3"),
    ("SAVE+10", "SAVE+10"),
    ("SAVE%2B10", "SAVE+10"),
    ("SAVE%2510", "SAVE%10"),
    ("type%25203", "type%203"),
    ("caf%C3%A9", "café"),
    ("SAVE%2f10", "SAVE/10"),
    ("SAVE10", "SAVE10"),
    ("SAVE%", "SAVE%"),
};
foreach (var test in cases)
{
    var actual = PromoCodePath.Decode(test.Input);
    if (actual != test.Expected)
        throw new Exception($"For '{test.Input}', expected '{test.Expected}', got '{actual}'.");
}
Console.WriteLine($"Passed {cases.Length} promo-code path regression cases.");