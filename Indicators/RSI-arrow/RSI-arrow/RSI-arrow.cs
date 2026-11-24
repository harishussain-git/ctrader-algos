using cAlgo.API;
using cAlgo.API.Indicators;

namespace cAlgo.Indicators
{
    [Indicator(IsOverlay = true, TimeZone = TimeZones.UTC)]
    public class RSI50_MA_ArrowFilter : Indicator
    {
        // ===== PARAMETERS =====

        [Parameter("RSI Period", DefaultValue = 14)]
        public int RsiPeriod { get; set; }

        [Parameter("MA Period", DefaultValue = 50)]
        public int MaPeriod { get; set; }

        [Parameter("MA Type", DefaultValue = MovingAverageType.Triangular)]
        public MovingAverageType MaType { get; set; }

        [Parameter("Arrow Offset (pips)", DefaultValue = 5)]
        public double ArrowOffset { get; set; }

        // ===== OUTPUTS =====

        [Output("Up Arrow", PlotType = PlotType.Points, LineColor = "Lime", Thickness = 3)]
        public IndicatorDataSeries UpArrow { get; set; }

        [Output("Down Arrow", PlotType = PlotType.Points, LineColor = "Red", Thickness = 3)]
        public IndicatorDataSeries DownArrow { get; set; }

        [Output("Moving Average", LineColor = "Cyan", Thickness = 2)]
        public IndicatorDataSeries MaLine { get; set; }

        // ===== INTERNAL =====

        private RelativeStrengthIndex rsi;
        private MovingAverage ma;

        protected override void Initialize()
        {
            rsi = Indicators.RelativeStrengthIndex(Bars.ClosePrices, RsiPeriod);
            ma = Indicators.MovingAverage(Bars.ClosePrices, MaPeriod, MaType);
        }

        public override void Calculate(int index)
        {
            if (index < 2)
                return;

            MaLine[index] = ma.Result[index];

            double rsiPrev = rsi.Result[index - 1];
            double rsiNow = rsi.Result[index];

            bool bullish = Bars.ClosePrices[index] > Bars.OpenPrices[index];
            bool bearish = Bars.ClosePrices[index] < Bars.OpenPrices[index];

            double offset = ArrowOffset * Symbol.PipSize;

            // BUY signal
            if (rsiPrev <= 50 &&
                rsiNow > 50 &&
                Bars.ClosePrices[index] > ma.Result[index] &&
                bullish)
            {
                UpArrow[index] = Bars.LowPrices[index] - offset;
            }
            else
            {
                UpArrow[index] = double.NaN;
            }

            // SELL signal
            if (rsiPrev >= 50 &&
                rsiNow < 50 &&
                Bars.ClosePrices[index] < ma.Result[index] &&
                bearish)
            {
                DownArrow[index] = Bars.HighPrices[index] + offset;
            }
            else
            {
                DownArrow[index] = double.NaN;
            }
        }
    }
}
