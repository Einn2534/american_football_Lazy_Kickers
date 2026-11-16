using System;
using System.Globalization;

namespace LazyKickers.UI
{
    public static class MoneyText
    {
        public static string Compact(long value)
        {
            if(value<0)throw new ArgumentOutOfRangeException(nameof(value));
            if(value<1000)return value.ToString(CultureInfo.InvariantCulture);
            decimal unit=value>=1_000_000_000?1_000_000_000m:value>=1_000_000?1_000_000m:1000m;
            string suffix=value>=1_000_000_000?"B":value>=1_000_000?"M":"K";
            return (Math.Floor(value/unit*10)/10).ToString("0.0",CultureInfo.InvariantCulture)+suffix;
        }
        public static string Rate(double value)=>value<1000?value.ToString("F2",CultureInfo.InvariantCulture):Compact((long)Math.Floor(value));
    }
}
