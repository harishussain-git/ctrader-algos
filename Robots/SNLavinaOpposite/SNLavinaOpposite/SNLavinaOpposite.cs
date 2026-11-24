using cAlgo.API;
using System.Linq;

namespace cAlgo.Robots
{
    [Robot(TimeZone = TimeZones.UTC, AccessRights = AccessRights.None)]
    public class LinearGridRecovery : Robot
    {
        [Parameter("Trade Direction", DefaultValue = TradeType.Buy)]
        public TradeType Direction { get; set; }

        [Parameter("Base Lot", DefaultValue = 0.01)]
        public double BaseLot { get; set; }

        [Parameter("Grid Step (pips)", DefaultValue = 50)]
        public double GridStep { get; set; }

        [Parameter("Target Basket Profit ($)", DefaultValue = 50)]
        public double TargetProfit { get; set; }

        [Parameter("Max Positions", DefaultValue = 10)]
        public int MaxPositions { get; set; }

        private string label;

        protected override void OnStart()
        {
            label = "LinearGrid_" + Direction;
        }

        protected override void OnTick()
        {
            var positions = Positions
                .Where(p => p.Label == label && p.SymbolName == SymbolName)
                .ToList();

            // Open first trade
            if (positions.Count == 0)
            {
                OpenNextPosition(1);
                return;
            }

            // Basket take profit
            double basketProfit = positions.Sum(p => p.NetProfit);
            if (basketProfit >= TargetProfit)
            {
                foreach (var pos in positions)
                    ClosePosition(pos);

                return;
            }

            if (positions.Count >= MaxPositions)
                return;

            // === CORRECT GRID REFERENCE ===
            double referencePrice;

            if (Direction == TradeType.Buy)
            {
                referencePrice = positions.Min(p => p.EntryPrice);
                double distancePips = (referencePrice - Symbol.Bid) / Symbol.PipSize;

                if (distancePips >= GridStep)
                    OpenNextPosition(positions.Count + 1);
            }
            else
            {
                referencePrice = positions.Max(p => p.EntryPrice);
                double distancePips = (Symbol.Ask - referencePrice) / Symbol.PipSize;

                if (distancePips >= GridStep)
                    OpenNextPosition(positions.Count + 1);
            }
        }

        private void OpenNextPosition(int index)
        {
            double volume = Symbol.QuantityToVolumeInUnits(BaseLot * index);

            ExecuteMarketOrder(
                Direction,
                SymbolName,
                volume,
                label
            );
        }
    }
}
