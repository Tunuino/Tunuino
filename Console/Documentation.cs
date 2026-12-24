using System.Diagnostics;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace Tunuino;

internal sealed partial class StartWindow
{
    internal enum HelpTopic { Engine, Logging, Wireless, Firmware, Rev, Boost, Lean, Egt, Warning, Advanced, OilCut, ExtraIgnition, ExtraFuel, Injection, Secondary, Warmup, Priming, Iat, Acceleration, Baro, Lambda, Adaptation, Overrun, EgtCorrection, CylinderAdjustments, FuelUsage, IgnitionSettings, IgnitionCorrection, IgnitionIdle, IgnitionAcc, CylinderTrim, KnockSensors, KnockSensing, KnockControl, IdleTarget, IdleSettings, OutputConfig, OutputModes, OpenBoost, BoostPid, BoostSolenoids, BoostTargets, AntiLag, Launch, RollingLaunch, Shiftcut, ThrottleBlip, PowerManagement, SpeedGear, WheelSetup, SensorSetup, SpeedLimit, DistanceCounters, TractionSetup, TargetSlip, CanSettings, CanModules, CanProtocols, ObdInput, CanAnalyzer, CanTest, CanInput, CanOutput, SensorCalibration, FilterCodes, InternalOutputs, MathChannels, BitBuilder, RateChange, ScriptCode, ScriptInputs, ScriptOutputs, ScriptValues, UserTables, TriggerHome, LambdaSensors, PulseInputs, AnalogInputs, Accelerometer, EgtSensors, AirCon, Alternator, AntiLagSolenoid, Bsd, PowerHold, PumpRelay, PumpPwm, StarterMotor, LambdaRelay, LinOutput, PwmTest, Speedometer, SyncPulse, TdcPulse, BlipSolenoid, WaterMeth, NitrousPurge, EcuErrors, InjectionTest, CylinderShutoff, TriggerLogger, TriggerScope, ProblemAin, ProblemOrder, ProblemSecondary, ProblemOutput, ProblemPulse, ProblemSpark }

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
        HelpTopic.ExtraIgnition=>"settings-tuning-extra_ignition_tables.html",
        HelpTopic.ExtraFuel=>"settings-tuning-extra_fuel_tables.html",
        HelpTopic.Injection=>"settings-fuel-fuel_inj_general.html",
        HelpTopic.BoostSolenoids=>"settings-boost_control-closed_loop_solenoids.html",
        HelpTopic.CanAnalyzer=>"settings-can-tools-analyzer.html",
        HelpTopic.ProblemAin=>"settings-diagnostics-tune_problems-ain_class_used_on_2_inputs.html",
        HelpTopic.ProblemOrder=>"settings-diagnostics-tune_problems-invalid_engine_firing_order.html",
        HelpTopic.ProblemSecondary=>"settings-diagnostics-tune_problems-no_secondary_injector_outputs_set.html",
        HelpTopic.ProblemOutput=>"settings-diagnostics-tune_problems-output_function_used_on_more_than_4_outputs.html",
        HelpTopic.ProblemPulse=>"settings-diagnostics-tune_problems-pulse_function_used_on_2_inputs.html",
        HelpTopic.ProblemSpark=>"settings-diagnostics-tune_problem-1cyl_wastedspark.html",
        HelpTopic.TriggerScope=>"settings-diagnostics-trigger_oscilloscope.html",
        HelpTopic.TriggerLogger=>"settings-diagnostics-trigger_logger.html",
        HelpTopic.CylinderShutoff=>"settings-diagnostics-temporary_cylinder_shutoff.html",
        HelpTopic.InjectionTest=>"settings-diagnostics_output_test.html",
        HelpTopic.EcuErrors=>"information-error_codes.html",
        HelpTopic.NitrousPurge=>"output_functions-nitrous_purge.html",
        HelpTopic.WaterMeth=>"output_functions-water_methanol_injection.html",
        HelpTopic.BlipSolenoid=>"output_functions-blip_valve.html",
        HelpTopic.TdcPulse=>"output_functions-tdc_pulse.html",
        HelpTopic.SyncPulse=>"output_functions-sync_pulse_out.html",
        HelpTopic.Speedometer=>"output_functions-speedometer_output.html",
        HelpTopic.PwmTest=>"output_functions-pwm_test_20hz_50_percent_duty.html",
        HelpTopic.LinOutput=>"output_functions-lin_bus_1_output.html",
        HelpTopic.LambdaRelay=>"output_functions-lambda_module_relay.html",
        HelpTopic.StarterMotor=>"output_functions-starter_motor_control.html",
        HelpTopic.PumpPwm=>"output_functions-electric_waterpump_control_pwm.html",
        HelpTopic.PumpRelay=>"output_functions-electric_waterpump_control_on_or_off.html",
        HelpTopic.PowerHold=>"output_functions-ecu_power_hold_relay.html",
        HelpTopic.Bsd=>"settings-inputs-bsd_protocol.html",
        HelpTopic.AntiLagSolenoid=>"output_functions-anti-lag_air_solenoid.html",
        HelpTopic.Alternator=>"output_functions-alternator_control.html",
        HelpTopic.AirCon=>"output_functions-ac_magnetic_clutch.html",
        HelpTopic.EgtSensors=>"settings-inputs-egt_sensors.html",
        HelpTopic.Accelerometer=>"settings-inputs-accelerometer.html",
        HelpTopic.AnalogInputs=>"settings-analog_inputs.html",
        HelpTopic.PulseInputs=>"settings-inputs-pulse.html",
        HelpTopic.LambdaSensors=>"settings-inputs-lambda_sensor.html",
        HelpTopic.TriggerHome=>"settings-inputs-triggers.html",
        HelpTopic.UserTables=>"settings-advanced-user_tables.html",
        HelpTopic.ScriptCode=>"settings-advanced-user_scripts-code.html",
        HelpTopic.ScriptInputs=>"settings-advanced-user_scripts-input_control.html",
        HelpTopic.ScriptOutputs=>"settings-advanced-user_scripts-output_functions.html",
        HelpTopic.ScriptValues=>"settings-advanced-user_scripts-rtvalues.html",
        HelpTopic.MathChannels=>"settings-advanced-math_channels.html",
        HelpTopic.BitBuilder=>"settings-advanced-bit_builder_channels.html",
        HelpTopic.RateChange=>"settings-advanced-rate_of_change.html",
        HelpTopic.InternalOutputs=>"settings-advanced-internal_output_system.html",
        HelpTopic.FilterCodes=>"settings-advanced_filters_error_codes.html",
        HelpTopic.SensorCalibration=>"settings-advanced-calibration.html",
        HelpTopic.CanOutput=>"settings-can-outputs.html",
        HelpTopic.CanInput=>"settings-can-inputs.html",
        HelpTopic.CanTest=>"settings-can-tools-test_output.html",
        HelpTopic.ObdInput=>"settings-can-obd2_input.html",
        HelpTopic.CanProtocols=>"settings-can_protocols.html",
        HelpTopic.CanModules=>"settings-can_modules.html",
        HelpTopic.CanSettings=>"settings-can-settings.html",
        HelpTopic.TargetSlip=>"settings-wheel_transmission_speed-target_slip.html",
        HelpTopic.TractionSetup=>"settings-wheel_transmission_speed-traction_control_setup.html",
        HelpTopic.DistanceCounters=>"settings-wheel_transmission_speed-distance_counters.html",
        HelpTopic.SpeedLimit=>"settings-wheel_transmission_speed-limiters.html",
        HelpTopic.SensorSetup=>"settings-wheel_transmission_speed-sensor_setup.html",
        HelpTopic.WheelSetup=>"settings-wheel_transmission_speed-wheel_setup.html",
        HelpTopic.SpeedGear=>"settings-wheel_transmission_speed-speed_gear.html",
        HelpTopic.PowerManagement=>"settings-motorsport-power_management.html",
        HelpTopic.ThrottleBlip=>"settings-motorsport-throttle_blip.html",
        HelpTopic.Shiftcut=>"settings-motorsport-shiftcut.html",
        HelpTopic.RollingLaunch=>"settings-motorsport-rolling_launch_control.html",
        HelpTopic.Launch=>"settings-motorsport-launch_control.html",
        HelpTopic.AntiLag=>"settings-motorsport-anti_lag.html",
        HelpTopic.BoostTargets=>"settings-boost_control-closed_loop_targets.html",
        HelpTopic.BoostPid=>"settings-boost_control-closed_loop_pid.html",
        HelpTopic.OpenBoost=>"settings-boost_control-open_loop.html",
        HelpTopic.OutputModes=>"settings-outputs_modes.html",
        HelpTopic.OutputConfig=>"settings-outputs-config.html",
        HelpTopic.IdleSettings=>"settings-idle_control-settings.html",
        HelpTopic.IdleTarget=>"settings-idle_control_target_rpm.html",
        HelpTopic.KnockControl=>"settings-ignition-knock_control.html",
        HelpTopic.KnockSensing=>"settings-ignition-knock_sensing.html",
        HelpTopic.KnockSensors=>"settings-ignition-knock_sensors.html",
        HelpTopic.CylinderTrim=>"settings-ignition-cylinder_angle_trim.html",
        HelpTopic.IgnitionAcc=>"settings-ignition_acc_correction.html",
        HelpTopic.IgnitionIdle=>"settings-ignition-idle_control.html",
        HelpTopic.IgnitionCorrection=>"settings-ignition-angle_correction.html",
        HelpTopic.IgnitionSettings=>"settings-ignition-ignition_settings.html",
        HelpTopic.FuelUsage=>"settings-fuel-virtual_fuel_tank.html",
        HelpTopic.CylinderAdjustments=>"settings-fuel-cylinder_adjustment.html",
        HelpTopic.EgtCorrection=>"settings-fuel-egt_correction.html",
        HelpTopic.Overrun=>"settings-fuel-overrun_fuel_cut.html",
        HelpTopic.Adaptation=>"settings-fuel-adaptation.html",
        HelpTopic.Lambda=>"settings-fuel-lambda_control.html",
        HelpTopic.Baro=>"settings-fuel-fuel_baro_trim.html",
        HelpTopic.Acceleration=>"settings-fuel-fuel_acc_enrich.html",
        HelpTopic.Iat=>"settings-fuel-fuel_iat_trim.html",
        HelpTopic.Priming=>"settings-fuel-fuel_prime.html",
        HelpTopic.Warmup=>"settings-fuel-fuel_start_warmup_ase.html",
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
        string body=source.Split(new[]{"<!--ZOOMRESTART-->"},2,StringSplitOptions.None).Last().Split(new[]{"<!-- hmpagebody_scroller -->"},2,StringSplitOptions.None).First();
        if(body.Length==source.Length || !source.Contains("<!--ZOOMRESTART-->") ||
            !source.Contains("<!-- hmpagebody_scroller -->"))throw new InvalidDataException();
        string Plain(string html)=>WebUtility.HtmlEncode(WebUtility.HtmlDecode(
            Regex.Replace(html,@"<[^>]*>","")).Trim());
        string title=Plain(Regex.Match(source,@"(?is)<title>(.*?)</title>").Groups[1].Value);
        var folder=Path.GetDirectoryName(path)!;
        var page=new StringBuilder("""
            <!doctype html><html lang="en"><meta charset="utf-8">
            <meta name="viewport" content="width=device-width, initial-scale=1">
            <meta http-equiv="Content-Security-Policy" content="default-src 'none'; img-src data:; style-src 'unsafe-inline'">
            <style>
            *{box-sizing:border-box}body{margin:0;color:#242830;font:15px/1.53 'Segoe UI',Arial,sans-serif}
            header{height:82px;background:#08090b;color:white;display:flex;align-items:center;gap:38px;padding:8px 26px;font-size:clamp(20px,3vw,36px);font-weight:300}
            header img{width:172px;display:block}nav{background:#f4f5f7;border-right:1px solid #bec3ca;padding-bottom:24px}
            .layout{display:grid;grid-template-columns:285px minmax(0,1fr);min-height:calc(100vh - 82px)}
            .bar,summary{background:linear-gradient(#f4f5f6,#d9dde1);border-bottom:1px solid #b2b7bc;padding:10px 20px;line-height:22px}
            summary{cursor:pointer;font-weight:600}nav strong,nav a{display:block;padding:5px 16px 5px 36px}
            nav strong{padding:14px 12px 4px 18px;font-size:16px}nav a{color:#253447;text-decoration:none;border-left:4px solid transparent;font-size:14px}
            nav a:hover{background:#e2ebf5}nav a[aria-current]{background:#d9ecff;color:#003e75;border-color:#087bbb;font-weight:600}
            .bar{color:#484f58;font-size:14px}.bar a{float:right;color:#203a72}article{padding:20px 30px 60px;max-width:1060px}
            h1{font-size:28px;line-height:1.2;margin:0 0 22px}h2{font-size:16px;background:#16181b;color:white;margin:22px 0 14px;padding:5px 10px}
            h3{color:#333399;font-size:16px;margin:17px 0 2px}h3:first-letter,h2:first-letter{text-transform:uppercase}
            p{margin:3px 0 8px}article img{max-width:100%;height:auto;display:block;margin:14px 0}
            @media(max-width:760px){.layout{display:block}header{gap:16px;padding:8px 14px;height:68px}header img{width:110px}
            nav{padding:0;border:0}details[open] div{max-height:180px;overflow:auto}article{padding:18px}.bar{padding:8px 14px}}
            @media print{header,nav,.bar{display:none}.layout{display:block}h2{color:black;background:none}}
            </style>
            """);
        page.Append("<title>Tunuino · ").Append(title).Append("</title><body id=\"top\"><header>");
        var logo=Path.Combine(folder,"images","logo-image-desk.png");
        if(File.Exists(logo))
            page.Append("<img alt=\"Tunuino\" src=\"data:image/png;base64,")
                .Append(Convert.ToBase64String(File.ReadAllBytes(logo))).Append("\">");
        page.Append("Tunuino Documentation</header><div class=\"layout\"><nav><details open><summary>Contents</summary><div>");
        string previous="",section="";
        foreach(var topic in ((HelpTopic[])Enum.GetValues(typeof(HelpTopic)))){
            string file=TopicFile(topic),other=Path.Combine(folder,file);
            if(!File.Exists(other))continue;
            string group=file.StartsWith("settings-configuration")?"Configuration":file.StartsWith("settings-fuel")?"Fuel":file.StartsWith("settings-ignition")?"Ignition":"Limits";
            if(previous!=group)page.Append("<strong>").Append(group).Append("</strong>");
            previous=group;
            bool selected=Path.GetFileName(path)==file;
            if(selected)section=group;
            var name=selected?title:Plain(Regex.Match(File.ReadAllText(other),@"(?is)<title>(.*?)</title>").Groups[1].Value);
            page.Append("<a href=\"").Append(file).Append(selected?"\" aria-current=\"page\">":"\">").Append(name).Append("</a>");
        }
        page.Append("</div></details></nav><main><div class=\"bar\"><a href=\"#top\">↑ Top</a>Tunuino &nbsp;›&nbsp; ")
            .Append(section).Append(" &nbsp;›&nbsp; ").Append(title).Append("</div><article><h1>").Append(title).Append("</h1>");
        body=Regex.Replace(body,@"(?is)<p\b[^>]*>(?:\s|&nbsp;|</?span\b[^>]*>)*</p>","");
        body=Regex.Replace(body,@"(?is)<(script|style)\b[^>]*>.*?</\1>","");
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
            else if(!part.StartsWith("<"))page.Append(WebUtility.HtmlEncode(WebUtility.HtmlDecode(part).Replace("OIl pressure cut","Oil pressure cut")));
        }
        return page.Append("</article></main></div></body></html>").ToString();
    }

    private void OpenDocumentation(HelpTopic topic)
    {
        string file=TopicFile(topic);
        string target="https://github.com/Tunuino/Tunuino_Documentation/blob/main/webhelp/"+file;
        try{
            string? local=LocalTopic(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),file);
            if(local!=null){
                string cache=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Tunuino","Help","reader2");
                Directory.CreateDirectory(cache);
                string root=Path.GetDirectoryName(local)!;
                foreach(var entry in ((HelpTopic[])Enum.GetValues(typeof(HelpTopic)))){
                    string name=TopicFile(entry),input=Path.Combine(root,name),output=Path.Combine(cache,name);
                    if(!File.Exists(input))continue;
                    if(name!=file && File.Exists(output) && File.GetLastWriteTimeUtc(output)>=File.GetLastWriteTimeUtc(input))continue;
                    try{File.WriteAllText(output,ReadTopic(input),Encoding.UTF8);}
                    catch(InvalidDataException) when(name!=file){}
                }
                target=Path.Combine(cache,file);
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
