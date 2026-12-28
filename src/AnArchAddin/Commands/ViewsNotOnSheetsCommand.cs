using System.Collections.Generic;
using System.Linq;
using System.Text;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;

namespace AnArch.Commands
{
    [Transaction(TransactionMode.ReadOnly)]
    public class ViewsNotOnSheetsCommand : IExternalCommand
    {
        public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
        {
            Document doc = commandData.Application.ActiveUIDocument.Document;

            var placedViewIds = new HashSet<long>(
                new FilteredElementCollector(doc)
                    .OfClass(typeof(Viewport))
                    .Cast<Viewport>()
                    .Select(vp => vp.ViewId.Value));

            var orphanViews = new FilteredElementCollector(doc)
                .OfClass(typeof(View))
                .Cast<View>()
                .Where(v => !v.IsTemplate
                            && v.ViewType != ViewType.DrawingSheet
                            && v.ViewType != ViewType.Schedule
                            && v.ViewType != ViewType.Legend
                            && v.ViewType != ViewType.Internal
                            && v.ViewType != ViewType.ProjectBrowser
                            && v.ViewType != ViewType.SystemBrowser
                            && !placedViewIds.Contains(v.Id.Value))
                .OrderBy(v => v.ViewType.ToString())
                .ThenBy(v => v.Name)
                .ToList();

            var sb = new StringBuilder();
            sb.AppendLine("Views not on sheets: " + orphanViews.Count);
            sb.AppendLine();
            foreach (View view in orphanViews.Take(100))
            {
                sb.AppendLine("- [" + view.ViewType + "] " + view.Name);
            }
            if (orphanViews.Count > 100)
            {
                sb.AppendLine("... and " + (orphanViews.Count - 100) + " more.");
            }
            if (orphanViews.Count == 0)
            {
                sb.AppendLine("Every view is placed on a sheet. Clean.");
            }

            TaskDialog.Show("An Arch - Views Not On Sheets", sb.ToString());
            return Result.Succeeded;
        }
    }
}
