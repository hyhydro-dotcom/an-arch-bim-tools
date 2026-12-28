using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;

namespace AnArch.Commands
{
    [Transaction(TransactionMode.ReadOnly)]
    public class AboutCommand : IExternalCommand
    {
        public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
        {
            string revitVersion = commandData.Application.Application.VersionNumber;
            TaskDialog.Show(
                "An Arch BIM Tools",
                "An Arch BIM Tools " + App.Version + "\n" +
                "Standalone add-in for Revit " + revitVersion + ".\n" +
                "No pyRevit required.\n\n" +
                "Architecture documentation and QA tools by An Arch.");
            return Result.Succeeded;
        }
    }
}
