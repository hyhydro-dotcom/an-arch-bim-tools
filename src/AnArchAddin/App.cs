using System;
using System.Reflection;
using Autodesk.Revit.UI;

namespace AnArch
{
    public class App : IExternalApplication
    {
        public const string TabName = "An Arch";
        public const string Version = "0.2.0";

        public Result OnStartup(UIControlledApplication application)
        {
            try
            {
                application.CreateRibbonTab(TabName);
            }
            catch (Autodesk.Revit.Exceptions.ArgumentException)
            {
            }

            RibbonPanel panel = application.CreateRibbonPanel(TabName, "An Arch");
            string assemblyPath = Assembly.GetExecutingAssembly().Location;

            panel.AddItem(new PushButtonData(
                "AnArchAbout",
                "About\nAn Arch",
                assemblyPath,
                "AnArch.Commands.AboutCommand")
            {
                ToolTip = "About An Arch BIM Tools",
                LongDescription = "Standalone An Arch BIM Tools for Revit. No pyRevit required."
            });

            panel.AddItem(new PushButtonData(
                "AnArchViewsNotOnSheets",
                "Views Not\nOn Sheets",
                assemblyPath,
                "AnArch.Commands.ViewsNotOnSheetsCommand")
            {
                ToolTip = "List views that are not placed on any sheet (read-only)",
                LongDescription = "Reports views not placed on sheets, excluding templates, sheets and schedules. Does not modify the model."
            });

            panel.AddItem(new PushButtonData(
                "AnArchWarningReport",
                "Warning\nReport",
                assemblyPath,
                "AnArch.Commands.WarningReportCommand")
            {
                ToolTip = "Group model warnings by description (read-only)",
                LongDescription = "Summarises Document.GetWarnings() grouped by description. Does not modify the model."
            });

            return Result.Succeeded;
        }

        public Result OnShutdown(UIControlledApplication application)
        {
            return Result.Succeeded;
        }
    }
}
