using cAlgo.API;
using System;
using System.Collections.Generic;

namespace cAlgo
{
    [Indicator(IsOverlay = true, TimeZone = TimeZones.UTC, AccessRights = AccessRights.None)]
    public class DailyPOC_Debug : Indicator
    {
        [Parameter("Rows (Bins)", DefaultValue = 200)]
        public int Rows { get; set; }

        [Parameter("Lookback Days", DefaultValue = 20)]
        public int LookbackDays { get; set; }

        [Parameter("POC Color", DefaultValue = "White")]
        public string PocColor { get; set; }

        private DateTime currentDay;
        private double dayHigh;
        private double dayLow;

        private Dictionary<int, double> volumeBins;
        private Dictionary<DateTime, double> pocHistory;

        protected override void Initialize()
        {
            volumeBins = new Dictionary<int, double>();
            pocHistory = new Dictionary<DateTime, double>();

            Print("DailyPOC initialized. LookbackDays = {0}", LookbackDays);
        }

        public override void Calculate(int index)
        {
            DateTime barDay = Bars.OpenTimes[index].Date;

            // New day
            if (index == 0 || barDay != currentDay)
            {
                if (index != 0)
                {
                    double? poc = CalculatePOC();
                    if (poc != null)
                    {
                        pocHistory[currentDay] = poc.Value;
                        DrawPOCLine(currentDay, poc.Value);
                        Print("POC drawn for {0}: {1}", currentDay.ToShortDateString(), poc.Value);
                    }
                }

                ResetDay(barDay, index);
            }

            dayHigh = Math.Max(dayHigh, Bars.HighPrices[index]);
            dayLow = Math.Min(dayLow, Bars.LowPrices[index]);

            double range = dayHigh - dayLow;
            if (range <= 0)
                return;

            double binSize = range / Rows;
            int binIndex = (int)Math.Floor((Bars.ClosePrices[index] - dayLow) / binSize);
            binIndex = Math.Max(0, Math.Min(Rows - 1, binIndex));

            double volume = Bars.TickVolumes[index];

            if (volumeBins.ContainsKey(binIndex))
                volumeBins[binIndex] += volume;
            else
                volumeBins[binIndex] = volume;
        }

        private void ResetDay(DateTime day, int index)
        {
            currentDay = day;
            dayHigh = Bars.HighPrices[index];
            dayLow = Bars.LowPrices[index];
            volumeBins.Clear();
        }

        private double? CalculatePOC()
        {
            if (volumeBins.Count == 0)
                return null;

            int pocBin = -1;
            double maxVol = 0;

            foreach (var kv in volumeBins)
            {
                if (kv.Value > maxVol)
                {
                    maxVol = kv.Value;
                    pocBin = kv.Key;
                }
            }

            if (pocBin < 0)
                return null;

            return dayLow + (pocBin + 0.5) * ((dayHigh - dayLow) / Rows);
        }

        private void DrawPOCLine(DateTime day, double price)
        {
            // Remove old lines beyond lookback
            foreach (var key in new List<DateTime>(pocHistory.Keys))
            {
                if ((day - key).TotalDays > LookbackDays)
                {
                    Chart.RemoveObject("POC_" + key.ToString("yyyyMMdd"));
                    pocHistory.Remove(key);
                }
            }

            string name = "POC_" + day.ToString("yyyyMMdd");

            // Draw as pure price-based horizontal line (FRVP style)
            Chart.DrawHorizontalLine(
                name,
                price,
                Color.FromName(PocColor),
                2,
                LineStyle.Solid
            );
        }

    }
}
