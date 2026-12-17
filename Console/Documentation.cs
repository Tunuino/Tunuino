using System.Diagnostics;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace Tunuino;

internal sealed partial class StartWindow
{
    internal enum HelpTopic { Engine, Logging, Wireless, Firmware, Rev, Boost, Lean, Egt, Warning, Advanced, OilCut, Injection, Secondary }

    internal static string TopicFile(HelpTopic topic)=>topic switch {
        HelpTopic.Engine=>"settings-configuration-engine_settings.html",
        HelpTopic.Logging=>"settings-configuration-ecu_logging_settings.html",
        HelpTopic.Wireless=>"settings-configuration-bluetooth.html",
        HelpTopic.Firmware=>"settings-configuration-manual_firmware_update.html",
        HelpTopic.Rev=>"settings-limits-rev_limit.html",
        HelpTopic.Boost=>"settings-limits-boost_cut.html",
        HelpTopic.Lean=>"settings-limits-lean_power_cut.html",
        HelpTopic.Egt=>"settings-limits-egt_power_cut.html",
        HelpTopic.Warning=>"settings-limits_warnings.html",
        HelpTopic.Advanced=>"settings-limits-advanced_warning_outputs.html",
        HelpTopic.OilCut=>"settings-limits-oil_pressure_cut.html",
        HelpTopic.Injection=>"settings-fuel-fuel_inj_general.html",
        HelpTopic.Secondary=>"settings-fuel-staged_injection.html",
        _=>throw new ArgumentOutOfRangeException(nameof(topic))
    };

    private void BindHelp(Label icon,HelpTopic topic)
    {
        icon.Name="topicHelp"+topic;
        icon.AccessibleName="Tunuino Documentation · "+topic;
        icon.Cursor=Cursors.Hand;
        icon.Click+=(_,_)=>OpenDocumentation(topic);
    }

    internal static string? LocalTopic(string documents,string file)
    {
        foreach(string root in new[]{
            Path.Combine(documents,"GitHub","Tunuino","Tunuino_Documentation"),
            Path.Combine(documents,"GitHub","Tunuino_Documentation"),
            Path.Combine(documents,"Tunuino_Documentation"),
            Path.Combine(AppContext.BaseDirectory,"Tunuino_Documentation")
        }){
            string path=Path.Combine(root,"webhelp",file);
            if(File.Exists(path))return path;
        }
        return null;
    }

    // Rebuild the reading view from text and local illustrations only.
    // The exported WebHelp shell contains scripts and external navigation.
    internal static string ReadTopic(string path)
    {
        string source=File.ReadAllText(path);
        string body=source.Split("<!--ZOOMRESTART-->",2).Last().Split("<!-- hmpagebody_scroller -->",2).First();
        if(body.Length==source.Length || !source.Contains("<!--ZOOMRESTART-->") ||
            !source.Contains("<!-- hmpagebody_scroller -->"))throw new InvalidDataException();
        string Plain(string html)=>WebUtility.HtmlEncode(WebUtility.HtmlDecode(
            Regex.Replace(html,@"<[^>]*>","")).Trim());
        string title=Plain(Regex.Match(source,@"(?is)<title>(.*?)</title>").Groups[1].Value);
        var page=new StringBuilder("""
            <!doctype html><meta charset="utf-8">
            <meta http-equiv="Content-Security-Policy" content="default-src 'none'; img-src data:; style-src 'unsafe-inline'">
            <style>body{font:16px/1.55 'Segoe UI',sans-serif;max-width:920px;margin:32px auto;padding:0 24px;color:#eee;background:#16171a}
            header{color:#ff5346;font-weight:bold}h1{border-bottom:2px solid #ee4033}h2{font-size:21px;color:#ff796a}h3{font-size:17px;color:#86d3ff;margin-bottom:4px}p{margin:4px 0 12px}img{max-width:100%;height:auto}</style>

            """);
        var logo=Path.Combine(Path.GetDirectoryName(path)!,"images","logo-image-desk.png");
        if(File.Exists(logo))
            page.Append("<header><img width=\"180\" alt=\"Tunuino\" src=\"data:image/png;base64,")
                .Append(Convert.ToBase64String(File.ReadAllBytes(logo))).Append("\"></header>");
        else page.Append("<header>Tunuino Documentation</header>");
        page.Append("<title>Tunuino · ").Append(title).Append("</title><h1>").Append(title).Append("</h1>");
        string closing="p";
        foreach(Match token in Regex.Matches(body,@"(?is)<img\b[^>]*>|<p\b[^>]*>|</p>|[^<]+|<[^>]*>")){
            string part=token.Value;
            if(part.StartsWith("<img",StringComparison.OrdinalIgnoreCase)){
                var image=Regex.Match(part,"(?i)src=\"(?:\\./)?images/([a-z0-9_ .()-]+\\.(png|jpe?g|gif))\"");
                if(!image.Success)continue;
                var file=Path.Combine(Path.GetDirectoryName(path)!,"images",image.Groups[1].Value);
                if(!File.Exists(file))continue;
                string type=image.Groups[2].Value.ToLowerInvariant();
                page.Append("<img alt=\"\" src=\"data:image/").Append(type=="jpg"?"jpeg":type)
                    .Append(";base64,").Append(Convert.ToBase64String(File.ReadAllBytes(file))).Append("\">");
            }else if(part.StartsWith("<p ",StringComparison.OrdinalIgnoreCase) || part=="<p>"){
                string tag=part.Contains("InternalHelpDefHeader")?"h2":part.Contains("InternalHelpDefName\"")?"h3":"p";
                page.Append('<').Append(tag).Append('>');
                closing=tag;
            }else if(part=="</p>")page.Append("</").Append(closing).Append('>');
            else if(part.StartsWith("<br"))page.Append("<br>");
            else if(!part.StartsWith('<'))page.Append(WebUtility.HtmlEncode(WebUtility.HtmlDecode(part)));
        }
        return page.ToString();
    }

    private void OpenDocumentation(HelpTopic topic)
    {
        string file=TopicFile(topic);
        string target="https://github.com/Tunuino/Tunuino_Documentation/blob/main/webhelp/"+file;
        try{
            string? local=LocalTopic(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),file);
            if(local!=null){
                var html=ReadTopic(local);
                string cache=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Tunuino","Help");
                Directory.CreateDirectory(cache);
                string output=Path.Combine(cache,file);
                File.WriteAllText(output,html,Encoding.UTF8);
                target=output;
            }
        }catch(Exception e) when(e is IOException or InvalidDataException or UnauthorizedAccessException){
            // Fall back to the same topic in the private repository.
        }
        try{Process.Start(new ProcessStartInfo(target){UseShellExecute=true});}
        catch(Exception e) when(e is System.ComponentModel.Win32Exception or InvalidOperationException){
            MessageBox.Show(this,e.Message,"Tunuino Documentation",MessageBoxButtons.OK,MessageBoxIcon.Warning);
        }
    }
}
