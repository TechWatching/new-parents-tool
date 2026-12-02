namespace LittleSips;

public static class AppLinkHub
{
    private static Uri? _pending;

    public static event EventHandler<Uri>? LinkReceived;

    public static void Publish(string? value)
    {
        if (Uri.TryCreate(value, UriKind.Absolute, out var uri))
        {
            if (LinkReceived is null)
            {
                _pending = uri;
            }
            else
            {
                LinkReceived.Invoke(null, uri);
            }
        }
    }

    public static Uri? ConsumePending()
    {
        var pending = _pending;
        _pending = null;
        return pending;
    }
}
