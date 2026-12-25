using System.Runtime.InteropServices.JavaScript;
using YesodScript.Runtime;

namespace YesodScript.Runtime.Raylib.Web;

public static partial class BrowserHost
{
    private static RaylibHost? _host;

    public static void Start()
    {
        Start(null);
    }

    public static void Start(Func<ISaveStorage?, GameVM>? vmFactory)
    {
        if (_host != null)
            throw new InvalidOperationException("The browser host has already been started.");

        WebBridge.Handler = SendToPage;

        var saveStorage = new BrowserSaveStorage();
        _host = vmFactory == null
            ? Bootstrap.CreateBrowserHostWithStorage(saveStorage)
            : Bootstrap.CreateBrowserHostWithStorageAndVMFactory(saveStorage, vmFactory);
    }

    [JSExport]
    public static bool UpdateFrame()
    {
        return _host?.UpdateFrame() ?? false;
    }

    [JSExport]
    public static void ResizeWindow(int width, int height)
    {
        if (width <= 0 || height <= 0)
            return;

        Raylib_cs.Raylib.SetWindowSize(width, height);
    }

    [JSExport]
    public static void Call(string function, string args)
    {
        _host?.Call(function, args);
    }

    [JSExport]
    public static string? GetFatalErrorText() => _host?.FatalErrorText;

    [JSExport]
    public static void Cleanup()
    {
        _host?.Cleanup();
        _host = null;
    }

    [JSImport("globalThis.localStorage.getItem")]
    private static partial string? GetLocalStorageItem(string key);

    [JSImport("globalThis.localStorage.setItem")]
    private static partial void SetLocalStorageItem(string key, string value);

    [JSImport("globalThis.__yesodWebSend")]
    private static partial void SendToPage(string function, string args);

    private sealed class BrowserSaveStorage : ISaveStorage
    {
        private const string KeyPrefix = "yesodscript.save.v1";

        public string? Read(string path) =>
            GetLocalStorageItem(GetStorageKey(path));

        public void Write(string path, string contents) =>
            SetLocalStorageItem(GetStorageKey(path), contents);

        private static string GetStorageKey(string path) =>
            $"{KeyPrefix}:{Uri.EscapeDataString(GameContent.GameId)}:{Uri.EscapeDataString(path)}";
    }
}
