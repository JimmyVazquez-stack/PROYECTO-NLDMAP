using Microsoft.AspNetCore.Components;
using NLDMAP.Application.Administration;

namespace NLDMAP.Server.Components.Shared.Feedback;

public abstract class OperationPageBase : ComponentBase
{
    [Inject] private ILogger<OperationPageBase> Logger { get; set; } = default!;
    protected bool Busy { get; private set; }
    protected string? Error { get; private set; }
    protected string? Notice { get; private set; }

    protected async Task RunAsync(Func<Task> action, string? success = null)
    {
        if (Busy)
            return;

        Busy = true;
        Error = null;
        Notice = null;
        try
        {
            await action();
            if (success is not null)
                Notice = success;
        }
        catch (AdministrationException exception)
        {
            Error = exception.Message;
        }
        catch (Exception exception)
        {
            Logger.LogError(exception, "Error al ejecutar la operación");
            Error = "No se pudo completar la operación. Actualiza e inténtalo nuevamente.";
        }
        finally
        {
            Busy = false;
        }
    }

    protected void SetNotice(string message) => Notice = message;
}
