using System;
using cAlgo.API;


namespace cAlgo.Robots
{
    [Robot(TimeZone = TimeZones.UTC, AccessRights = AccessRights.None)]
    public class BasicBuyGrid : Robot
    {
        [Parameter("Lot Size", DefaultValue = 0.01)]
        public double LotSize { get; set; }

        [Parameter("Label", DefaultValue = "BasicBuyGrid")]
        public string BotLabel { get; set; }

        [Parameter("Initial TP (pips)", DefaultValue = 0)]
        public double InitialTakeProfitPips { get; set; }

        [Parameter("Breakeven Buffer (pips)", DefaultValue = 0)]
        public double BreakevenBufferPips { get; set; }

protected override void OnStart()
{
    var volumeInUnits = Symbol.NormalizeVolumeInUnits(Symbol.QuantityToVolumeInUnits(LotSize), RoundingMode.ToNearest);
    var tpPips = InitialTakeProfitPips > 0 ? (double?)InitialTakeProfitPips : null;

    ExecuteMarketOrder(TradeType.Buy, SymbolName, volumeInUnits, BotLabel, takeProfitPips: tpPips);
}


        protected override void OnTick()
        {
            foreach (var position in Positions.FindAll(BotLabel, SymbolName, TradeType.Buy))
            {
                double entryPrice = position.EntryPrice;
                if (!position.TakeProfit.HasValue)
                    continue;

                var tpPrice = position.TakeProfit.Value;
                var tpPips = Math.Abs((tpPrice - entryPrice) / Symbol.PipSize);

                // Must have TP set, and TP pips must be > 0
                if (tpPips <= 0)
                    continue;

                var halfTpPrice = entryPrice + ((tpPrice - entryPrice) / 2.0);

                // If price is in positive side and crossed half of designed TP
                if (Symbol.Bid >= halfTpPrice)
                {
                    var breakevenPrice = Symbol.NormalizePrice(entryPrice + (Symbol.PipSize * BreakevenBufferPips));
                    // Only modify SL if not already at (or beyond) breakeven
                    if (!position.StopLoss.HasValue || position.StopLoss.Value < breakevenPrice)
                    {
                        ModifyPosition(position, breakevenPrice, position.TakeProfit);
                    }
                }

            }
        }
    }
}
