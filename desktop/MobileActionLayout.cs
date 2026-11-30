using Microsoft.Web.WebView2.WinForms;
namespace G_Pokefarm;
public sealed partial class ShellForm
{
    private int mobileActionAccount;
    private Rectangle mobileActionBounds;
    private bool PrepareMobileActionView(int id,WebView2 browser)
    {
        if(mobileActionAccount==0)return false;
        if(id!=mobileActionAccount){browser.Visible=false;return true;}
        browser.Region?.Dispose();browser.Region=null;
        browser.Bounds=mobileActionBounds;browser.Visible=true;browser.BringToFront();
        return true;
    }
}
