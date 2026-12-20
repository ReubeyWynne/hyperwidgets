using System.Text;

namespace Hyper.Tests;

internal static class KitRendering
{
    internal static string Html(Widget widget)
    {
        var result = PageRenderer.Render(widget, Hosts.Context(Hosts.For(false)));
        try
        {
            return Encoding.UTF8.GetString(result.Out.Written);
        }
        finally
        {
            result.Out.Dispose();
        }
    }
}
