using System;
using System.Collections.Generic;
using cAlgo.API;

namespace cAlgo.Robots
{
    [Robot(AccessRights = AccessRights.None)]
    public class SimpleSpreadAndRangeUI : Robot
    {
        [Parameter("ADR Lookback Days", DefaultValue = 20)]
        public int AdrDays { get; set; }

        // Spread
        private double minSpread = double.MaxValue;
        private double maxSpread = 0;
        private double todayMaxSpread = 0;

        // Range
        private double dayHigh;
        private double dayLow;
        private DateTime currentDay;
        private List<double> dailyRanges = new List<double>();

        protected override void OnStart()
        {
            currentDay = Server.Time.Date;
            dayHigh = Symbol.Bid;
            dayLow = Symbol.Bid;
        }

        protected override void OnTick()
        {
            double spreadPips = Symbol.Spread / Symbol.PipSize;
            double price = Symbol.Bid;

            // Spread tracking
            minSpread = Math.Min(minSpread, spreadPips);
            maxSpread = Math.Max(maxSpread, spreadPips);
            todayMaxSpread = Math.Max(todayMaxSpread, spreadPips);

            // Range tracking
            dayHigh = Math.Max(dayHigh, price);
            dayLow = Math.Min(dayLow, price);

            // New day
            if (Server.Time.Date != currentDay)
            {
                double rangePips = (dayHigh - dayLow) / Symbol.PipSize;

                dailyRanges.Add(rangePips);
                if (dailyRanges.Count > AdrDays)
                    dailyRanges.RemoveAt(0);

                dayHigh = price;
                dayLow = price;
                todayMaxSpread = 0;
                currentDay = Server.Time.Date;
            }

            DrawUI(spreadPips);
        }

        private void DrawUI(double spread)
        {
            double todayRange = (dayHigh - dayLow) / Symbol.PipSize;
            double adr = CalculateADR();
            double adrUsage = adr > 0 ? (todayRange / adr) * 100 : 0;

            string text =
                $"BROKER LIVE ANALYTICS\n" +
                $"-----------------------------\n" +
                $"Current Spread : {spread:F2} pips\n" +
                $"Min Spread     : {minSpread:F2}\n" +
                $"Max Spread     : {maxSpread:F2}\n" +
                $"Today Max Sprd : {todayMaxSpread:F2}\n\n" +

                $"DAILY RANGE (ADR STYLE)\n" +
                $"-----------------------------\n" +
                $"Today Range    : {todayRange:F1} pips\n" +
                $"ADR ({AdrDays}d)      : {adr:F1} pips\n" +
                $"ADR Used Today : {adrUsage:F0}%";

            Chart.DrawStaticText(
                "AnalyticsUI",
                text,
                VerticalAlignment.Top,
                HorizontalAlignment.Left,
                Color.LightSteelBlue
            );
        }

        private double CalculateADR()
        {
            if (dailyRanges.Count == 0)
                return 0;

            double sum = 0;
            foreach (double r in dailyRanges)
                sum += r;

            return sum / dailyRanges.Count;
        }
    }
}
