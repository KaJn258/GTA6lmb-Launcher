using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Mousse;

namespace KaJn {
internal partial class Config {
    // id | canonical controls.ini key | label | engine default | choices | other accepted aliases
    static readonly string[] Inputs = {
        "keyboard_driving|keyboard_driving|键盘驾驶|on|on,off",
        "INPUT_VEH_ACCELERATE|vehicle_throttle|加速 / 前进|W||INPUT_VEH_CAR_ACCELERATE",
        "INPUT_VEH_BRAKE|vehicle_brake|刹车 / 倒车|S||INPUT_VEH_CAR_BRAKE",
        "INPUT_VEH_HANDBRAKE|handbrake|手刹|Space",
        "horn|horn|氮气 / 鸣笛 · LS|none||INPUT_VEH_HORN",
        "INPUT_VEH_HEADLIGHT_NEXT|headlights|车灯|none",
        "radio_wheel|radio_wheel|电台 / 载具菜单|none",
        "vehicle_auto_center|vehicle_auto_center|驾驶镜头自动回正|auto|auto,on,off",
        "Sensitivity|sensitivity|鼠标灵敏度|1.000|0.10,0.135,0.25,0.50,0.75,0.86,1.000,1.25,1.50,1.75,2.00,2.50,3.00",
        "StickLookSensitivity|stick_look_sensitivity|摇杆视角灵敏度|0.135|0.02,0.05,0.135,0.25,0.50",
        "InvertY|invert_y|反转鼠标 Y 轴|off|on,off",
        "NativeAim|nativeaim|直连鼠标视角|on|on,off",
        "MenuMouse|menumouse|地图鼠标操作|on|on,off",
        "MoveUp|move_up|步行前进|W","MoveDown|move_down|步行后退|S",
        "MoveLeft|move_left|向左 / 左转|A","MoveRight|move_right|向右 / 右转|D",
        "RT|shoot_key|射击 · RT|X","LT|aim_key|瞄准 · LT|Z",
        "RB|cover|掩体 · RB|Q","LB|weapon_wheel|武器轮盘 · LB|Tab",
        "A|sprint|冲刺 / 确认 · A|Shift","B|reload|换弹 / 取消 · B|R",
        "X|jump|跳跃 · X|Space","Y|enter_vehicle|上下车 · Y|F",
        "LS|crouch|蹲伏 · LS|Ctrl","RS|look_behind|回头看 · RS|C",
        "focus|focus|特殊能力 · LS + RS|CapsLock","walk|walk|慢走|none",
        "View|view|视角 · View|V||back,select","Menu|menu|菜单|Esc||start",
        "DpadUp|dpad_up|方向键上|Up","DpadDown|dpad_down|方向键下|Down",
        "DpadLeft|dpad_left|方向键左|Left","DpadRight|dpad_right|方向键右|Right",
        "right_stick_mouse|right_stick_mouse|鼠标模拟右摇杆|Alt||rightstickmouse",
        "flight_throttle_up|flight_throttle_up|飞行 · 加速|none",
        "flight_throttle_down|flight_throttle_down|飞行 · 减速|none",
        "flight_yaw_left|flight_yaw_left|飞行 · 左偏航|none",
        "flight_yaw_right|flight_yaw_right|飞行 · 右偏航|none",
        "flight_pitch_up|flight_pitch_up|飞行 · 抬头|none",
        "flight_pitch_down|flight_pitch_down|飞行 · 低头|none",
        "flight_roll_left|flight_roll_left|飞行 · 左翻滚|none",
        "flight_roll_right|flight_roll_right|飞行 · 右翻滚|none",
        "flight_fire|flight_fire|飞行 · 开火|none","flight_gear|flight_gear|飞行 · 起落架|none"
    };
    static readonly HashSet<string> single=new HashSet<string>(
        "MoveUp MoveDown MoveLeft MoveRight RT LT INPUT_VEH_HANDBRAKE right_stick_mouse".Split(' '));
    static readonly HashSet<string> named=new HashSet<string>(
        ("MOUSE1 LMB LEFTMOUSE MOUSE2 RMB RIGHTMOUSE MOUSE3 MMB MOUSE4 XBUTTON1 MOUSE5 XBUTTON2 SPACE SPACEBAR SHIFT LSHIFT LEFT_SHIFT LEFTSHIFT RSHIFT RIGHT_SHIFT RIGHTSHIFT CTRL CONTROL LCTRL LCONTROL LEFT_CTRL LEFTCTRL RCTRL RCONTROL RIGHT_CTRL RIGHTCTRL ALT MENU LALT LMENU LEFT_ALT LEFTALT RALT RMENU RIGHT_ALT RIGHTALT TAB ENTER RETURN ESC ESCAPE BACKSPACE BACK UP ARROW_UP DOWN ARROW_DOWN LEFT ARROW_LEFT RIGHT ARROW_RIGHT CAPSLOCK CAPS INSERT INS DELETE DEL HOME END PAGEUP PGUP PAGEDOWN PGDN NUMMULTIPLY NUMPADMULTIPLY NUM* NUMADD NUMPADADD NUMPLUS NUM+ NUMSUBTRACT NUMPADSUBTRACT NUMMINUS NUM- NUMDECIMAL NUMPADDECIMAL NUM. NUMDIVIDE NUMPADDIVIDE NUM/ MINUS - EQUALS PLUS = COMMA PERIOD DOT . SLASH / SEMICOLON LBRACKET [ RBRACKET ] BACKSLASH \\ GRAVE TILDE QUOTE '").Split(' '),StringComparer.OrdinalIgnoreCase);
    public static bool ValidBinding(string value,string key=""){
        if(value.Length>90||String.IsNullOrWhiteSpace(value))return false;
        if(value.Equals("none",StringComparison.OrdinalIgnoreCase))return true;
        if(single.Contains(key)&&value.Contains(","))return false;
        return value.Split(',').Select(s=>s.Trim()).All(s=>named.Contains(s)||
            Regex.IsMatch(s,@"^(?:[a-z0-9]|0x[0-9a-f]{1,2}|F(?:[1-9]|1[0-2])|num(?:pad)?[0-9])$",RegexOptions.IgnoreCase));
    }
    static string[] Names(string[] row){
        return new[]{row[0],row[1]}.Concat(row.Length>5?row[5].Split(','):new string[0]).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
    }
    static string Value(Ini file,string[] names){
        foreach(string k in names){
            string s=file.Read(k,"").Split('#')[0].Trim();
            if(s!="")return s;
        }
        return "";
    }
    static bool Builtin(Ini ctl){
        return new[]{"default","modern","classic","vodka"}.Contains(ctl.Read("profile","").ToLowerInvariant());
    }
    public bool Driving {get{return Get("keyboard_driving").Value=="on";}}
    static bool IsChoice(string[] row){return row.Length>4 && row[4]!="";}
    void ReadInput(){
        var ctl=new Ini(Core.P("controls.ini"));
        bool inherit=!Builtin(ctl)&&ctl.Read("inherit_bindings","1")!="0";
        foreach(string line in Inputs){
            var row=line.Split('|');var id=row[0];var names=Names(row);bool choice=IsChoice(row);
            string v=Value(ctl,names);bool fromMenu=v!="";
            if(!fromMenu&&(inherit||choice))v=Value(Keys,names);
            if(v=="")v=row[3];
            if(!choice){
                v=String.Join(", ",v.Split('@')[0].Split(',').Select(s=>s.Trim()).Where(s=>s!=""&&s.ToLowerInvariant()!="none"&&s.ToLowerInvariant()!="unbound"));
                if(v=="")v="none";
            }else if(id!="Sensitivity"){
                if(v=="1"||v=="true")v="on";
                if(v=="0"||v=="false")v="off";
            }
            string hint=choice?"修改后重新进入游戏生效。":single.Contains(id)?"输入一个英文键名，取消绑定填 none。":"多个键用英文逗号分隔，取消绑定填 none。";
            if(id=="keyboard_driving")hint="开启后，驾驶座使用独立油门、刹车和手刹。关闭时沿用扳机。";
            if(id=="horn")hint="驾驶时按住触发左摇杆点击（LS）：全油门且车辆装有氮气时加速，否则鸣笛。左 Shift 与 N 均可触发，步行时左 Shift 保持原功能。";
            if(id=="INPUT_VEH_ACCELERATE")hint="驾驶座油门，默认 W。与步行前进可分别设置。";
            if(id=="INPUT_VEH_BRAKE")hint="默认 S，行驶时刹车，停车后倒车。";
            if(id=="NativeAim")hint="开启使用原生 1:1 直连鼠标镜头，进入接线、开锁、钓鱼、解密等需要右摇杆的小游戏时鼠标自动改为 360° 右摇杆；关闭后鼠标移动始终模拟右摇杆（松开停止后回中）。";
            if(id=="StickLookSensitivity")hint="关闭直连鼠标视角时的右摇杆每像素偏转幅度（默认 0.135），也决定按住鼠标模拟右摇杆/小游戏 360° 摇杆的移动速度。";
            if(id=="right_stick_mouse")hint="按住后鼠标控制 360° 右摇杆并保持当前角度，松开回中；直连视角下会暂停镜头。锁定镜头的小游戏和武器轮盘无需按住也会自动启用。";
            if(id=="MenuMouse")hint="控制地图指针、拖动和点击。";
            if(fromMenu)hint+="  ·  已读取 F10 设置";
            Fields.Add(new Field(new[]{"键鼠与手柄","bind",id,row[2],hint,choice?row[4]:"none"},v));
        }
    }
    static void UpdateBindings(Ini keys,Ini ctl,List<Field> changed){
        foreach(var f in changed){
            var row=Inputs.First(s=>s.StartsWith(f.Key+"|",StringComparison.Ordinal)).Split('|');
            var names=Names(row);
            string value=f.Key=="keyboard_driving"?(f.Value=="on"?"1":"0"):f.Value;
            bool overridden=Value(ctl,names)!="" || (!IsChoice(row)&&(Builtin(ctl)||ctl.Read("inherit_bindings","1")=="0"));
            if(overridden){
                if(!IsChoice(row)&&Builtin(ctl)){ctl.Set("profile","custom");ctl.Set("inherit_bindings","0");}
                foreach(string key in names)ctl.Remove(key);
                ctl.Set(row[1],value);
            }
            keys.Set(f.Key,value);
            if(f.Key=="INPUT_VEH_ACCELERATE"||f.Key=="INPUT_VEH_BRAKE"){
                string suffix=f.Key.Substring("INPUT_VEH_".Length);
                foreach(string kind in new[]{"CAR_","BOAT_"})keys.Set("INPUT_VEH_"+kind+suffix,value);
                if(suffix=="ACCELERATE")keys.Set("INPUT_VEH_OAR_DRIVEN_BOAT_ACCELERATE",value);
                keys.Set("INPUT_VEH_UNDOCK_FROM_"+(suffix=="ACCELERATE"?"ACCELERATE":"REVERSE"),value);
            }
        }
    }
    // Presets remain editable after a switch. The header records their origin,
    // not whether the current bindings still equal the preset byte for byte.
    static readonly string[] InputProfiles={"Frontier","Vodka","VB"};
    public static string InputOrigin(){
        string path=Core.P("controls.ini");
        if(!File.Exists(path))return "";
        var ctl=new Ini(path);
        if(Builtin(ctl)||ctl.Read("inherit_bindings","1")=="0")return "";
        var header=File.ReadLines(path).FirstOrDefault();
        return InputProfiles.FirstOrDefault(name=>header=="# "+name+" / KaJn")??"";
    }
    public static void Profile(string name){
        if(!InputProfiles.Contains(name))throw new IOException("未知的键鼠预设。");
        Library.Ready();
        // Ship VB inside the launcher so existing 0.7 installations can use it.
        string input=name=="VB"?Core.ReadResource("vb").Replace("\r\n","\n").Replace("\n","\r\n"):
            File.ReadAllText(Core.P(@"KaJn\input\"+name+".ini"));
        if(String.IsNullOrWhiteSpace(input))throw new IOException("键鼠预设为空，未更改设置。");
        var files=new List<string>{Core.P("bindings.ini"),Core.P("controls.ini")};
        var options=new Ini(Core.P("options.ini"));
        bool resetPrompts=name=="VB"&&options.Read("prompts","auto")!="auto";
        if(resetPrompts)files.Add(options.PathName);
        var backup=Core.Backup("input");
        foreach(var file in files)Core.SaveCopy(file,backup);
        try{
            Core.Write(files[0],input);
            Core.Write(files[1],"# "+name+" / KaJn\r\nprofile = custom\r\ninherit_bindings = 1\r\n");
            if(resetPrompts){options.Set("prompts","auto");options.Save();}
        }catch{RestoreFiles(files,backup);throw;}
    }
    static void RestoreFiles(IEnumerable<string> files,string backup){
        foreach(var path in files){
            var bak=Path.Combine(backup,Path.GetFileName(path));
            if(File.Exists(bak))File.Copy(bak,path,true);else if(File.Exists(path))File.Delete(path);
        }
    }
    void SaveBindings(List<Field> changed) {
        var keys=new Ini(Keys.PathName);var ctl=new Ini(Core.P("controls.ini"));
        var files=new[]{keys.PathName,ctl.PathName};
        var backup=Core.Backup("input");
        foreach(var f in files)Core.SaveCopy(f,backup);
        UpdateBindings(keys,ctl,changed);
        try{keys.Save();ctl.Save();}
        catch{RestoreFiles(files,backup);throw;}
        Keys=keys;
    }
    public const string MfgPath=@"bin\mfg\MFGUnlocker.dll";
    public static bool HasMfg(){
        string path=Core.P(MfgPath);
        return File.Exists(path)&&Core.Hash(path)=="AE31D1D40AD47C017E7A61C94B40EE828475EBC544BF4A84711C70B7FA46DB7C";
    }
}
}
