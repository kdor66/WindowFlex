using System.Collections.Concurrent;
using System.Windows.Automation;
using WindowFlex.Core;

namespace WindowFlex.WindowEngine;

internal sealed class UiaProbe : IDisposable
{
    private sealed class Request
    {
        public required PointI Point;
        public required AppProfile Profile;
        public readonly TaskCompletionSource<bool> Completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }
    private BlockingCollection<Request>? _queue;
    private bool _disposed;

    private void Replace()
    {
        var old = _queue;
        old?.CompleteAdding();
        var queue = new BlockingCollection<Request>(1);
        _queue = queue;
        var thread = new Thread(() =>
        {
            try
            {
                foreach (var request in queue.GetConsumingEnumerable())
                {
                    try
                    {
                        var element = AutomationElement.FromPoint(new System.Windows.Point(request.Point.X, request.Point.Y));
                        var current = element.Current;
                        bool invoke = (bool)element.GetCurrentPropertyValue(AutomationElement.IsInvokePatternAvailableProperty);
                        request.Completion.TrySetResult(ControlTypeClassifier.Classify(current.ControlType.ProgrammaticName,
                            current.IsKeyboardFocusable, invoke, request.Profile));
                    }
                    catch { request.Completion.TrySetResult(false); }
                }
            }
            finally { queue.Dispose(); }
        }) { IsBackground = true, Name = "WindowFlex UIA" };
        thread.SetApartmentState(ApartmentState.MTA);
        thread.Start();
    }

    /// <summary>A cold UIA stack exceeds the timeout budget, so load it before the first real gesture.</summary>
    public void WarmUp()
    {
        var thread = new Thread(() =>
        {
            try { _ = AutomationElement.RootElement.Current.ControlType; }
            catch (Exception) { }
        }) { IsBackground = true, Name = "WindowFlex UIA warm-up" };
        thread.SetApartmentState(ApartmentState.MTA);
        thread.Start();
    }

    public bool Check(PointI point, AppProfile profile, int timeout)
    {
        if (_disposed || timeout <= 0) return false;
        if (_queue is null) Replace();
        var request = new Request { Point = point, Profile = profile };
        _queue!.Add(request);
        if (request.Completion.Task.Wait(timeout)) return request.Completion.Task.Result;
        Replace();
        return false;
    }

    public void Dispose() { _disposed = true; _queue?.CompleteAdding(); }
}

