using System;
using cAlgo.API;
using cAlgo.API.Indicators;

namespace cAlgo.Robots
{
    [Robot(TimeZone = TimeZones.UTC, AccessRights = AccessRights.None)]
    public class RSI50CrossFiltered : Robot
    {
        // ========= PARAMETERS =========

        [Parameter("Base Lot Size", DefaultValue = 0.01)]
        public double BaseLot { get; set; }

        [Parameter("Reset Lot After Trades", DefaultValue = 5)]
        public int ResetAfterTrades { get; set; }

        [Parameter("RSI Period", DefaultValue = 14)]
        public int RsiPeriod { get; set; }

        [Parameter("RSI Buffer", DefaultValue = 2.0)]
        public double RsiBuffer { get; set; }

        [Parameter("Stop Loss (pips)", DefaultValue = 40)]
        public double StopLossPips { get; set; }

        [Parameter("Take Profit (pips)", DefaultValue = 20)]
        public double TakeProfitPips { get; set; }

        // ========= INTERNAL =========

        private RelativeStrengthIndex rsi;
        private double currentLot;
        private int tradeCounter;

        protected override void OnStart()
        {
            rsi = Indicators.RelativeStrengthIndex(Bars.ClosePrices, RsiPeriod);
            currentLot = BaseLot;
            tradeCounter = 0;
        }

        protected override void OnBar()
        {
            // One trade at a time
            if (Positions.Count > 0)
                return;

            double rsiPrev = rsi.Result.Last(1);
            double rsiNow = rsi.Result.LastValue;

            bool bullishCandle = Bars.ClosePrices.Last(1) > Bars.OpenPrices.Last(1);
            bool bearishCandle = Bars.ClosePrices.Last(1) < Bars.OpenPrices.Last(1);

            // ===== BUY =====
            if (rsiPrev <= 50 &&
                rsiNow > 50 + RsiBuffer &&
                bullishCandle)
            {
                OpenTrade(TradeType.Buy);
            }

            // ===== SELL =====
            else if (rsiPrev >= 50 &&
                     rsiNow < 50 - RsiBuffer &&
                     bearishCandle)
            {
                OpenTrade(TradeType.Sell);
            }
        }

        private void OpenTrade(TradeType type)
        {
            ExecuteMarketOrder(
                type,
                SymbolName,
                Symbol.QuantityToVolumeInUnits(currentLot),
                "RSI50",
                StopLossPips,
                TakeProfitPips
            );

            tradeCounter++;

            // Reset logic
            if (tradeCounter >= ResetAfterTrades)
            {
                currentLot = BaseLot;
                tradeCounter = 0;
            }
        }
    }
}
