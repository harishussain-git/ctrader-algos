using System;
using cAlgo.API;
using cAlgo.API.Internals;

namespace cAlgo.Robots
{
    [Robot(TimeZone = TimeZones.UTC, AccessRights = AccessRights.None)]
    public class LondonBreakoutLadderMM : Robot
    {
        // ===== PARAMETERS =====

        [Parameter("Base Lot", DefaultValue = 0.01)]
        public double BaseLot { get; set; }

        [Parameter("Stop Loss (pips)", DefaultValue = 10)]
        public int StopLossPips { get; set; }

        [Parameter("Take Profit (pips)", DefaultValue = 20)]
        public int TakeProfitPips { get; set; }

        [Parameter("Asian Start Hour", DefaultValue = 0)]
        public int AsianStartHour { get; set; }

        [Parameter("Asian End Hour", DefaultValue = 5)]
        public int AsianEndHour { get; set; }

        [Parameter("London Entry Hour", DefaultValue = 8)]
        public int LondonEntryHour { get; set; }

        [Parameter("Max Lot", DefaultValue = 0.08)]
        public double MaxLot { get; set; }

        [Parameter("Lot Multiplier", DefaultValue = 2.0)]
        public double LotMultiplier { get; set; }

        [Parameter("Lot Reset Count", DefaultValue = 10)]
        public int LotResetCount { get; set; }

        [Parameter("Invert Trade Direction", DefaultValue = false)]
        public bool InvertTrades { get; set; }

        // ===== INTERNAL STATE =====

        private double currentLot;
        private DateTime currentTradeDate;
        private double asianHigh;
        private double asianLow;
        private bool ordersPlaced;
        private int tradeCounter;
        private bool positionOpenedToday;

        protected override void OnStart()
        {
            currentLot = BaseLot;
            currentTradeDate = DateTime.MinValue;
            tradeCounter = 0;
        }

        protected override void OnBar()
        {
            var now = Server.Time;

            // ===== DAILY RESET =====
            if (now.Date != currentTradeDate.Date)
            {
                asianHigh = double.MinValue;
                asianLow = double.MaxValue;
                ordersPlaced = false;
                positionOpenedToday = false;
                currentTradeDate = now.Date;
            }

            // ===== BUILD ASIAN RANGE =====
            if (now.Hour >= AsianStartHour && now.Hour < AsianEndHour)
            {
                asianHigh = Math.Max(asianHigh, Bars.HighPrices.Last(1));
                asianLow = Math.Min(asianLow, Bars.LowPrices.Last(1));
            }

            // ===== LONDON ENTRY =====
            if (!ordersPlaced &&
                !positionOpenedToday &&
                Positions.Count == 0 &&
                now.Hour == LondonEntryHour &&
                asianHigh > asianLow)
            {
                DrawLondonLine(now);
                PlaceBreakoutOrders();
                ordersPlaced = true;
            }
        }

        private void PlaceBreakoutOrders()
        {
            var volume = Symbol.QuantityToVolumeInUnits(currentLot);

            if (!InvertTrades)
            {
                // NORMAL BREAKOUT
                PlaceStopOrder(TradeType.Buy, SymbolName, volume, asianHigh, "LondonBuy", StopLossPips, TakeProfitPips);
                PlaceStopOrder(TradeType.Sell, SymbolName, volume, asianLow, "LondonSell", StopLossPips, TakeProfitPips);
            }
            else
            {
                // INVERTED FADE
                PlaceLimitOrder(TradeType.Sell, SymbolName, volume, asianHigh, "LondonSellInv", StopLossPips, TakeProfitPips);
                PlaceLimitOrder(TradeType.Buy, SymbolName, volume, asianLow, "LondonBuyInv", StopLossPips, TakeProfitPips);
            }
        }

        protected override void OnPositionOpened(Position position)
        {
            if (positionOpenedToday)
                return;

            positionOpenedToday = true;

            // Cancel remaining pending orders
            foreach (var order in PendingOrders)
                CancelPendingOrder(order);
        }

        protected override void OnPositionClosed(Position position)
        {
            tradeCounter++;

            if (position.GrossProfit > 0)
                currentLot *= LotMultiplier;
            else
                currentLot = Math.Max(BaseLot, currentLot / LotMultiplier);

            if (currentLot > MaxLot)
                currentLot = MaxLot;

            if (tradeCounter >= LotResetCount)
            {
                currentLot = BaseLot;
                tradeCounter = 0;
            }
        }

        private void DrawLondonLine(DateTime time)
        {
            var name = "LondonLine_" + time.Date.ToString("yyyyMMdd");
            Chart.DrawVerticalLine(name, time, Color.Cyan, 1, LineStyle.DotsRare);
        }
    }
}
