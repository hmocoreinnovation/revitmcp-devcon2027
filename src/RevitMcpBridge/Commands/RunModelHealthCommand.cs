using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using RevitMcpBridge.Handlers;
using RevitMcpContracts.Dtos;

namespace RevitMcpBridge.Commands;

[Transaction(TransactionMode.ReadOnly)]
public sealed class RunModelHealthCommand : IExternalCommand
{
    public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
    {
        var doc = commandData.Application.ActiveUIDocument?.Document;
        if (doc == null)
        {
            TaskDialog.Show("Model Health Check", "Please open a Revit project (.rvt) before running Model Health Check.");
            return Result.Cancelled;
        }

        var response = ModelHealthCheckHandler.ExecuteCheckModelHealth(doc, new CheckModelHealthRequest
        {
            GenerateHtmlReport = true,
            OpenHtmlInBrowser = true
        });

        if (!response.Ok)
        {
            message = response.Error ?? "Failed to execute Model Health Check.";
            return Result.Failed;
        }

        return Result.Succeeded;
    }
}
