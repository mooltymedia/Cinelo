namespace MooltyMovie.Mobile;

public static class BackgroundWork
{
    public static async Task RunAsync(Func<Task> work)
    {
        ArgumentNullException.ThrowIfNull(work);

#if IOS
        var application = UIKit.UIApplication.SharedApplication;
        nint task = 0;
        task = application.BeginBackgroundTask(() => application.EndBackgroundTask(task));
#endif
        try
        {
            await work();
        }
        catch (Exception exception)
        {
            System.Diagnostics.Trace.TraceError(exception.ToString());
        }
#if IOS
        finally
        {
            application.EndBackgroundTask(task);
        }
#endif
    }
}
