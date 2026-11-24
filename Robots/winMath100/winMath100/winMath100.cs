using cAlgo.API;
using cAlgo.API.Internals;
using System.Linq;
using System;

namespace cAlgo.Robots
{
    [Robot(TimeZone = TimeZones.UTC, AccessRights = AccessRights.None)]
    public class CoreGridSequenceWithGUI : Robot
    {
        // ================= PARAMETERS =================

        [Parameter("Grid Size (pips)", DefaultValue = 30)]
        public int GridSizePips { get; set; }

        [Parameter("Grid Steps", DefaultValue = 3)]
        public int GridSteps { get; set; }

        [Parameter("Base Lot", DefaultValue = 0.01)]
        public double BaseLot { get; set; }

        // ================= INTERNAL =================

        private double gridSizePrice;
        private double centerPrice;

        private TextBlock gui;

        // IMPORTANT: rebuild flag (prevents freeze)
        private bool rebuildGridRequested = false;

        // ================= START =================

        protected override void OnStart()
        {
            gridSizePrice = GridSizePips * Symbol.PipSize;
            StartNewSequence();
            InitGUI();
        }

        // ================= SEQUENCE =================

        private void StartNewSequence()
        {
            CancelAllPendings();
            centerPrice = Symbol.Bid;
            PlaceFullGrid();
        }

        private void PlaceFullGrid()
        {
            for (int level = 1; level <= GridSteps; level++)
            {
                PlaceGridOrder(level, TradeType.Buy);
                PlaceGridOrder(level, TradeType.Sell);
            }
        }

        private void PlaceGridOrder(int level, TradeType type)
        {
            double lot = BaseLot * level;

            double rawVol = Symbol.QuantityToVolumeInUnits(lot);
            double normVol = Symbol.NormalizeVolumeInUnits(rawVol, RoundingMode.ToNearest);
            long volume = (long)normVol;

            double price = type == TradeType.Buy
                ? centerPrice + level * gridSizePrice
                : centerPrice - level * gridSizePrice;

            // avoid duplicates
            if (PendingOrders.Any(o =>
                o.SymbolName == SymbolName &&
                o.TradeType == type &&
                Math.Abs(o.TargetPrice - price) < Symbol.PipSize))
                return;

            PlaceStopOrder(type, SymbolName, volume, price);
        }

        // ================= EVENTS =================

        protected override void OnPositionOpened(Position position)
        {
            // DO NOT place orders here (causes freeze)
            rebuildGridRequested = true;
        }

        protected override void OnPositionClosed(Position position)
        {
            // If ALL positions are closed → start next sequence
            if (!Positions.Any(p => p.SymbolName == SymbolName))
            {
                StartNewSequence();
            }
        }

        // ================= TICK =================

        protected override void OnTick()
        {
            // SAFE grid rebuild
            if (rebuildGridRequested)
            {
                rebuildGridRequested = false;
                PlaceFullGrid();
            }

            UpdateGUI();
        }

        // ================= GUI =================

        private void InitGUI()
        {
            gui = new TextBlock
            {
                FontSize = 12,
                Margin = 10,
                Text = ""
            };

            Chart.AddControl(gui);
        }

        private void UpdateGUI()
        {
            double buyLots = Positions
                .Where(p => p.SymbolName == SymbolName && p.TradeType == TradeType.Buy)
                .Sum(p => p.VolumeInUnits / Symbol.LotSize);

            double sellLots = Positions
                .Where(p => p.SymbolName == SymbolName && p.TradeType == TradeType.Sell)
                .Sum(p => p.VolumeInUnits / Symbol.LotSize);

            double netLots = buyLots - sellLots;

            double floatingPL = Positions
                .Where(p => p.SymbolName == SymbolName)
                .Sum(p => p.NetProfit);

            string trend =
                Symbol.Bid > centerPrice ? "UP" :
                Symbol.Bid < centerPrice ? "DOWN" : "NEUTRAL";

            // ===== Virtual TP / SL =====

            double tpPrice = centerPrice + GridSteps * gridSizePrice;
            double slPrice = centerPrice - GridSteps * gridSizePrice;

            double tpProfit = CalculateBasketPLAtPrice(tpPrice);
            double slLoss = CalculateBasketPLAtPrice(slPrice);

            gui.Text =
                $"SEQUENCE CENTER : {centerPrice:F5}\n" +
                $"TREND           : {trend}\n\n" +

                $"BUY LOTS        : {buyLots:F2}\n" +
                $"SELL LOTS       : {sellLots:F2}\n" +
                $"NET LOTS        : {netLots:F2}\n\n" +

                $"FLOATING P/L    : {floatingPL:F2}\n\n" +

                $"TP PRICE        : {tpPrice:F5}\n" +
                $"TP PROFIT       : {tpProfit:F2}\n\n" +

                $"SL PRICE        : {slPrice:F5}\n" +
                $"SL LOSS         : {slLoss:F2}";
        }

        private double CalculateBasketPLAtPrice(double price)
        {
            double pl = 0;

            foreach (var pos in Positions.Where(p => p.SymbolName == SymbolName))
            {
                double diffPips = pos.TradeType == TradeType.Buy
                    ? (price - pos.EntryPrice) / Symbol.PipSize
                    : (pos.EntryPrice - price) / Symbol.PipSize;

                pl += diffPips * pos.VolumeInUnits * Symbol.PipValue / Symbol.LotSize;
            }

            return pl;
        }

        // ================= HELPERS =================

        private void CancelAllPendings()
        {
            foreach (var o in PendingOrders.Where(o => o.SymbolName == SymbolName))
                CancelPendingOrder(o);
        }
    }
}
