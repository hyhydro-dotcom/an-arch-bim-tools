using System.Collections.Generic;
using System.Linq;
using System.Text;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;

namespace AnArch.Commands
{
    [Transaction(TransactionMode.ReadOnly)]
    public class WarningReportCommand : IExternalCommand
    {
        public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
        {
            Document doc = commandData.Application.ActiveUIDocument.Document;
            IList<FailureMessage> warnings = doc.GetWarnings();

            var sb = new StringBuilder();
            sb.AppendLine("Total warnings: " + warnings.Count);
            sb.AppendLine();

            var groups = warnings
                .GroupBy(w => w.GetDescriptionText())
                .Select(g => new { Description = g.Key, Count = g.Count() })
                .OrderByDescending(g => g.Count)
                .ToList();

            foreach (var group in groups.Take(50))
            {
                sb.AppendLine(group.Count + "x  " + group.Description);
            }
            if (groups.Count > 50)
            {
                sb.AppendLine("... and " + (groups.Count - 50) + " more warning types.");
            }
            if (warnings.Count == 0)
            {
                sb.AppendLine("No warnings. Clean model.");
            }

            TaskDialog.Show("An Arch - Warning Report", sb.ToString());
            return Result.Succeeded;
        }
    }
}
