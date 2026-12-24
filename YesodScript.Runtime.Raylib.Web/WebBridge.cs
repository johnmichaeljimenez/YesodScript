using YesodScript.Engine.Core;

namespace YesodScript.Runtime.Raylib.Web;

public static class WebBridge
{
    public static Action<string, string>? Handler { get; set; }

    public static void Send(string function, string args) =>
        Handler?.Invoke(function, args);
}

public class WebSend : GameCommand
{
    [CommandParameter]
    private string function = "";

    [CommandParameter]
    private string args = "";

    public override void OnEnter()
    {
        WebBridge.Send(function, args);
    }
}
