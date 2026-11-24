using System;
using cAlgo.API;

namespace cAlgo.Indicators
{
    [Indicator(IsOverlay = true, AccessRights = AccessRights.None)]
    public class ManualGridOverlay : Indicator
    {
        // ===== PARAMETERS =====

        [Parameter("Grid Size (pips)", DefaultValue = 10)]
        public double GridPips { get; set; }

        [Parameter("Grid Count (Each Side)", DefaultValue = 20)]
        public int GridCount { get; set; }

        [Parameter("Grid Line Color", DefaultValue = "Gray")]
        public Color GridColor { get; set; }

        [Parameter("Line Thickness", DefaultValue = 1)]
        public int LineThickness { get; set; }

        [Parameter("Center Price (0 = current)", DefaultValue = 0)]
        public double CenterPriceInput { get; set; }

        // ===== INTERNAL =====

        private const string CenterLineName = "MG_Center";

        protected override void Initialize()
        {
            double centerPrice = CenterPriceInput > 0
                ? CenterPriceInput
                : Symbol.Bid;

            // Draw draggable center line
            Chart.DrawHorizontalLine(
                CenterLineName,
                centerPrice,
                Color.Yellow,
                2,
                LineStyle.Solid
            );
        }

        public override void Calculate(int index)
        {
            var centerObj = Chart.FindObject(CenterLineName) as ChartHorizontalLine;
            if (centerObj == null)
                return;

            double centerPrice = centerObj.Y; // ✅ correct property
            double gridStep = GridPips * Symbol.PipSize;

            // Remove old grid lines
            for (int i = 1; i <= GridCount; i++)
            {
                Chart.RemoveObject($"MG_Up_{i}");
                Chart.RemoveObject($"MG_Down_{i}");
            }

            // Draw grid lines
            for (int i = 1; i <= GridCount; i++)
            {
                double upPrice = centerPrice + (i * gridStep);
                double downPrice = centerPrice - (i * gridStep);

                Chart.DrawHorizontalLine(
                    $"MG_Up_{i}",
                    upPrice,
                    GridColor,
                    LineThickness,
                    LineStyle.Dots
                );

                Chart.DrawHorizontalLine(
                    $"MG_Down_{i}",
                    downPrice,
                    GridColor,
                    LineThickness,
                    LineStyle.Dots
                );
            }
        }
    }
}
