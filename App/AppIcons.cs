using System.Reflection;

namespace LiteRec;

internal static class AppIcons
{
    private static Icon? _app;
    private static Icon? _recording;
    private static Bitmap? _appBitmap;

    public static Icon App => _app ??= LoadIcon("LiteRec.Assets.app.ico");
    public static Icon Recording => _recording ??= LoadIcon("LiteRec.Assets.rec.ico");

    /// <summary>High resolution RGBA logo used in the header.</summary>
    public static Bitmap AppBitmap => _appBitmap ??= LoadBitmap("LiteRec.Assets.app.png");

    private static Icon LoadIcon(string resourceName)
    {
        using Stream? stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resourceName);
        if (stream == null)
        {
            throw new InvalidOperationException($"Missing embedded icon resource: {resourceName}");
        }
        return new Icon(stream);
    }

    private static Bitmap LoadBitmap(string resourceName)
    {
        using Stream? stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resourceName);
        if (stream == null)
        {
            throw new InvalidOperationException($"Missing embedded image resource: {resourceName}");
        }
        using var source = new Bitmap(stream);
        return new Bitmap(source);
    }
}
