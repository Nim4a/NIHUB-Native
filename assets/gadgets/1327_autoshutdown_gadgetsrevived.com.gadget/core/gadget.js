
var timeout=null;

function init()
 {

 if (System.Gadget.Settings.readString("Hours") == "")
	{
		Cancel();
	    initBackround();
	}
	else
	{
	    initBackround();
	    enableFScheck();
	    shuttime.innerText = formatnumber(Math.floor(System.Gadget.Settings.readString("Hours")))
		                   + ":"
                           + formatnumber(Math.floor(System.Gadget.Settings.readString("Minutes")))
        noset.style.visibility = "hidden";
        clock.style.visibility = "hidden";
        canc.style.visibility = "visible";


    if (System.Gadget.Settings.readString("action") == "Action=shutdown")
	{
		 ImgSh.style.visibility = "visible";
		 ImgHb.style.visibility = "hidden";
		 ImgRe.style.visibility = "hidden";
		 ImgLo.style.visibility = "hidden";
		 ImgSl.style.visibility = "hidden";
		 ImgLg.style.visibility = "hidden";
	}
	else  if (System.Gadget.Settings.readString("action") == "Action=restart")
	{
		 ImgRe.style.visibility = "visible";
		 ImgSh.style.visibility = "hidden";
		 ImgHb.style.visibility = "hidden";
		 ImgLo.style.visibility = "hidden";
		 ImgSl.style.visibility = "hidden";
		 ImgLg.style.visibility = "hidden";
	}
	else  if (System.Gadget.Settings.readString("action") == "Action=hibernation")
	{
		 ImgHb.style.visibility = "visible";
		 ImgRe.style.visibility = "hidden";
		 ImgSh.style.visibility = "hidden";
		 ImgLo.style.visibility = "hidden";
		 ImgSl.style.visibility = "hidden";
		 ImgLg.style.visibility = "hidden";
	}
	else  if (System.Gadget.Settings.readString("action") == "Action=lockon")
	{
		 ImgLo.style.visibility = "visible";
		 ImgHb.style.visibility = "hidden";
		 ImgRe.style.visibility = "hidden";
		 ImgSh.style.visibility = "hidden";
		 ImgSl.style.visibility = "hidden";
		 ImgLg.style.visibility = "hidden";
	}
	else  if (System.Gadget.Settings.readString("action") == "Action=suspend")
	{
		 ImgLo.style.visibility = "hidden";
		 ImgHb.style.visibility = "hidden";
		 ImgRe.style.visibility = "hidden";
		 ImgSh.style.visibility = "hidden";
		 ImgSl.style.visibility = "visible";
		 ImgLg.style.visibility = "hidden";
	}
	else  if (System.Gadget.Settings.readString("action") == "Action=logoff")
	{
		 ImgLo.style.visibility = "hidden";
		 ImgHb.style.visibility = "hidden";
		 ImgRe.style.visibility = "hidden";
		 ImgSh.style.visibility = "hidden";
		 ImgSl.style.visibility = "hidden";
		 ImgLg.style.visibility = "visible";
	}

	if (System.Gadget.Settings.readString("autoLD") == "Repeat=ON")
	{
		 ImgAL.style.visibility = "visible";
	}
	  else
	  {
	  	 ImgAL.style.visibility = "hidden";
	  }

       loadSettings.style.visibility = "hidden";
       UpdateTime();
	}

}

function InitSettings()
 {
 if (System.Gadget.Settings.readString("chkButton") == "ButtonSet=Six")
 {
 	ButtonSet6.checked = true;
 }
 else if (System.Gadget.Settings.readString("chkButton") == "ButtonSet=Five_H")
 {
 	ButtonSet5H.checked = true;
 }
 else
 {
 	ButtonSet5S.checked = true;
 }

 if (System.Gadget.Settings.readString("chkShut") == "yes")
	{
		chkShutdown.checked = true;
	}
	else
	{
		chkShutdown.checked = false;
	}

  if (System.Gadget.Settings.readString("chkRest") == "yes")
	{
		chkRestart.checked = true;
	}
	else
	{
		chkRestart.checked = false;
	}

  if (System.Gadget.Settings.readString("chkHibe") == "yes")
	{
		chkHibernation.checked = true;
	}
	else
	{
		chkHibernation.checked = false;
	}
  if (System.Gadget.Settings.readString("chkLogoff") == "yes")
	{
		chkLogoff.checked = true;
	}
	else
	{
		chkLogoff.checked = false;
	}
  if (System.Gadget.Settings.readString("chkLock") == "yes")
	{
		chkLock.checked = true;
	}
	else
	{
		chkLock.checked = false;
	}
  if (System.Gadget.Settings.readString("chkSlee") == "yes")
	{
		chkSleep.checked = true;
	}
	else
	{
		chkSleep.checked = false;
	}

	 if (System.Gadget.Settings.readString("chkAtLD") == "yes")
	{
		chkAutoLoad.checked = true;
	}
	else
	{
		chkAutoLoad.checked = false;
	}

	 if (System.Gadget.Settings.readString("chkFrSl") == "yes")
	{
		chkForceSleep.checked = true;
	}
	else
	{
		chkForceSleep.checked = false;
	}

initBackroundSettings();
ShowSkin();

 for(var i = 0; i < 24; i++)
		{
			var newoption = document.createElement("option");
			newoption.text = formatnumber(i);
			newoption.value = i;
			Hours.add(newoption);

		}
for(var i = 0; i < 24; i++)
		{
			var newoption = document.createElement("option");
			newoption.text = formatnumber(i);
			newoption.value = i;
			Hours1.add(newoption);
		}
  for(var i = 0; i < 60; i++)
		{
			var newoption = document.createElement("option");
			newoption.text = formatnumber(i);
			newoption.value = i;
			Minutes.add(newoption);
		}

 for(var i = 0; i < 60; i++)
		{
			var newoption = document.createElement("option");
			newoption.text = formatnumber(i);
			newoption.value = i;

			Minutes1.add(newoption);
		}

       var hourSetting = System.Gadget.Settings.readString("Hours");
		if (hourSetting != "")
			Hours.value = hourSetting;
		else
			Hours.value = 0;

		var minuteSetting = System.Gadget.Settings.readString("Minutes");
		if (minuteSetting != "")
			Minutes.value = minuteSetting;
		else
			Minutes.value = 0;

			enableSet()
}

function initBackround()
 {
   enableButtonSet();
   if (System.Gadget.Settings.readString("CurrSkin") == "")
	{
		CurrSkin = 0;
	}
	else
	{
		CurrSkin = Math.floor(System.Gadget.Settings.readString("CurrSkin"));
	}

	background.src = "skins/" + Skins[CurrSkin] + ".png" ;
        }

function initBackroundSettings()
 {

   if (System.Gadget.Settings.readString("CurrSkin") == "")
	{
		CurrSkin = 0;
	}
	else
	{
		CurrSkin = Math.floor(System.Gadget.Settings.readString("CurrSkin"));
	}
        }

//======================================= TIMER ===========================================

function formatnumber(num)
 {
		if(parseInt(num) < 10)
			return "0"+parseInt(num);
		else
			return num;
	}

function UpdateTime()
 {

 var shutdownHours = Math.floor(System.Gadget.Settings.readString("Hours")) * 3600;
 var shutdownMinutes = Math.floor(System.Gadget.Settings.readString("Minutes")) * 60;
 var shutdownTime = shutdownHours + shutdownMinutes

 var now = new Date();
 var nowHours = now.getHours() * 3600;
 var nowMinutes = now.getMinutes() * 60;
 var nowSecs = now.getSeconds();
 var now = nowHours + nowMinutes + nowSecs
 var secleft

  if(shutdownTime>now)
                {
                    secleft = shutdownTime - now;
                }
                else if(shutdownTime<now)
                {
                 secleft = shutdownTime + 86400 - now;
                }
                else
                {

                	if (System.Gadget.Settings.readString("action") == "Action=shutdown")
	                        {
		                        shutdown()
                                return;
	                        }
 						else  if (System.Gadget.Settings.readString("action") == "Action=restart")
	                          {
		                       restart()
                                return;
	                      }
						else  if (System.Gadget.Settings.readString("action") == "Action=hibernation")
	                          {
		                       hibernation()
                                return;
	                      }
	                    else  if (System.Gadget.Settings.readString("action") == "Action=suspend")
	                          {
		                       sleep()
                                return;
                          }
	     				else  if (System.Gadget.Settings.readString("action") == "Action=lockon")
	                          {
		                       lockon()
                                return;
	                      }
	                    else
	                          {
		                       logoff()
                                return;
	                      }


                }
   var hours = formatnumber(Math.floor(secleft/3600));
                secleft-=hours*3600;
   var minutes = formatnumber(Math.floor(secleft/60));
                secleft-=minutes*60;
   var seconds = formatnumber(Math.floor(secleft));
                secleft-=seconds;
   var str = "";
                str = hours + ":" + minutes + ":" + seconds;
                contain.innerText=str;
                clearTimeout(timeout);
                timeout=setTimeout("UpdateTime()", 1000);
            }

//=========================================================================================

function toggleShortcuts()
 {

 if (ImgCover.style.visibility == "hidden")
			{
         ImgCover.style.visibility = "visible";
         down.src="images/_up.png"
         down.alt="Uncover Buttons"
			}
		else
			{
		ImgCover.style.visibility = "hidden";
        down.src="images/_down.png"
        down.alt="Cover Buttons"
			}
}

function pause(ms)
{
var date = new Date();
var curDate = null;

do { curDate = new Date(); }
while(curDate-date < ms);
}

//======================================= Actions =========================================

function shutdown()
{
setTimeout('doshutdown()',1002);
	if (System.Gadget.Settings.readString("autoLD") == "Repeat=ON")
	 {
  	 Reset() }
 	 else
 	  {
 	 	Cancel () }
}

function hibernation()
{
setTimeout('dohibernation()',1002);
 	if (System.Gadget.Settings.readString("autoLD") == "Repeat=ON")
	 {
  	 Reset() }
 	 else
 	  {
 	 	Cancel () }
}

function logoff()
{
setTimeout('dologoff()',1002);
 	if (System.Gadget.Settings.readString("autoLD") == "Repeat=ON")
	 {
  	 Reset() }
 	 else
 	  {
 	 	Cancel () }
}

function restart()
{
setTimeout('dorestart()',1002);
 	if (System.Gadget.Settings.readString("autoLD") == "Repeat=ON")
	 {
  	 Reset() }
 	 else
 	  {
 	 	Cancel () }
}

function lockon()
{
setTimeout('dolockon()',1002);
 	if (System.Gadget.Settings.readString("autoLD") == "Repeat=ON")
	 {
  	 Reset() }
 	 else
 	  {
 	 	Cancel () }
}

function sleep()
{
if (System.Gadget.Settings.readString("ForceSleep") == "ForceSleep=ON")
 {
setTimeout('startForceSleep()',1002);
 }
 else
 {
setTimeout('dosuspend()',1002);
 }
 hide()
 	if (System.Gadget.Settings.readString("autoLD") == "Repeat=ON")
	 {
  	 Reset() }
 	 else
 	  {
 	 	Cancel () }
}

/* ── اکشن‌های برق ─────────────────────────────────────────────────────
   قبلاً هر تابع یک ActiveXObject("WScript.Shell") می‌ساخت و کدِ خروج را
   نمی‌دید. روی سیستمی که هایبرنیت خاموش است، `shutdown -h` بی‌صدا شکست
   می‌خورد و کاربر فکر می‌کرد دکمه کار نمی‌کند («کلیک می‌کنی کار نمی‌کند»).
   حالا از RPCِ میزبان (power.run) استفاده می‌کنیم که ok/code/err برمی‌گرداند
   و در صورت شکست، پیام روی خودِ پنل نشان داده می‌شود. نام توابع دست‌نخورده
   است تا همهٔ onclick‌های موجود کار کنند. */
/* پیامِ شکست بدونِ تغییرِ ارتفاع پنل: همان خطِ توضیح (small) بازنویسی
   می‌شود. پنجرهٔ فلای‌اوت اندازهٔ ثابت دارد (شیم برای role=flyout اندازه
   گزارش نمی‌کند)، پس افزودنِ یک ردیف تازه بریده می‌شد. */
function asrErr(msg) {
  try {
    var sm = document.querySelector(".fo-titles small");
    if (sm) {
      if (!sm.getAttribute("data-orig")) sm.setAttribute("data-orig", sm.textContent);
      sm.textContent = msg;
      sm.style.color = "var(--accent)";
      sm.style.fontWeight = "600";
      if (!sm.getAttribute("title")) sm.setAttribute("title", "Control Panel → Power Options → Choose what the power buttons do → Hibernate را روشن کن.");
      return;
    }
  } catch (e) { }
}
function asrRun(kind, legacyCmd) {
  var r = null;
  try { r = (window.__ghRpc ? window.__ghRpc("power.run", [kind]) : null); } catch (e) { r = null; }
  if (r && r.ok) {
    try { System.Gadget.Flyout.show = false; } catch (e) { }
    return true;
  }
  if (r && r.err === "hibernate is not enabled on this PC") {
    asrErr("هایبرنیت روی این سیستم فعال نیست — از «خواب» استفاده کن.");
    return false;
  }
  if (r) {
    asrErr("انجام نشد (کد " + (r.code != null ? r.code : "?") + ").");
    return false;
  }
  /* میزبانِ قدیمی/مرورگر: همان مسیرِ ActiveX */
  try { new ActiveXObject("WScript.Shell").Run(legacyCmd); } catch (e) { asrErr("اجرا نشد."); return false; }
  return true;
}
function doshutdown()   { asrRun("shutdown",  "shutdown -s -f -t 00"); }
function dohibernation(){ asrRun("hibernate", "shutdown -h -f"); }
function dorestart()    { asrRun("restart",   "shutdown -r -f -t 00"); }
function dologoff()     { asrRun("logoff",    "shutdown -l -f"); }
function dolockon()     { asrRun("lock",      "rundll32.exe user32.dll,LockWorkStation"); }
function dosuspend()    { asrRun("sleep",     "rundll32.exe powrprof.dll,SetSuspendState"); }
//=================================== Reset / Cancel ======================================

function Reset ()
{
    Cancel();
    setTimeout('getSettings()',1001);
}

function Cancel()
 {
   loadSettings.style.visibility = "visible";
   noset.style.visibility = "visible";
   clock.style.visibility = "hidden";
   canc.style.visibility = "hidden";
   ImgSh.style.visibility = "hidden";
   ImgRe.style.visibility = "hidden";
   ImgHb.style.visibility = "hidden";
   ImgLo.style.visibility = "hidden";
   ImgSl.style.visibility = "hidden";
   ImgAL.style.visibility = "hidden";
   ImgLg.style.visibility = "hidden";

   shuttime.innerText = "--:-- "
   contain.innerText = "--:--:-- ";
   System.Gadget.Settings.writeString("Hours", "");
   System.Gadget.Settings.writeString("Minutes", "");
   System.Gadget.Settings.writeString("action", "Action=none");
   System.Gadget.Settings.writeString("autoLD", "Repeat=OFF");
   System.Gadget.Settings.writeString("chkShut", "no");
   System.Gadget.Settings.writeString("chkRest", "no");
   System.Gadget.Settings.writeString("chkHibe", "no");
   System.Gadget.Settings.writeString("chkLogoff", "no");
   System.Gadget.Settings.writeString("chkSlee", "no");
   System.Gadget.Settings.writeString("chkLock", "no");
   System.Gadget.Settings.writeString("chkAtLd", "no");
   getINI();
   enableFScheck();
   clearTimeout(timeout);
}

//======================================= SETTINGS ========================================

System.Gadget.settingsUI = "settings.html";
System.Gadget.onSettingsClosing = SettingsClosing;

var Skins = new Array();
Skins[0] = "back";
Skins[1] = "back1";
Skins[2] = "back2";
Skins[3] = "back3";
Skins[4] = "back4";
Skins[5] = "back5";
Skins[6] = "back6";
Skins[7] = "back7";
Skins[8] = "back8";
Skins[9] = "back9";
Skins[10] = "back10";
Skins[11] = "back11";
Skins[12] = "back12";
Skins[13] = "back13";
Skins[14] = "back14";
Skins[15] = "back15";
Skins[16] = "back16";
Skins[17] = "back17";
Skins[18] = "back18";
Skins[19] = "back19";
Skins[20] = "back20";
Skins[21] = "back21";
Skins[22] = "back22";
Skins[23] = "back23";
Skins[24] = "back24";
Skins[25] = "back25";
Skins[26] = "back26";
Skins[27] = "back27";
Skins[28] = "back28";
Skins[29] = "back29";
Skins[30] = "back30";
Skins[31] = "back31";
Skins[32] = "back32";
Skins[33] = "back33";
Skins[34] = "back34";
Skins[35] = "back35";
Skins[36] = "back36";
Skins[37] = "back37";
Skins[38] = "back38";
Skins[39] = "back39";
Skins[40] = "back40";
Skins[41] = "back41";
var CurrSkin = 0;

function SettingsClosing(event)
{
	if (event.closeAction == event.Action.commit)
	{
		if (ButtonSet6.checked == true)
		{
 			System.Gadget.Settings.writeString("chkButton", "ButtonSet=Six");;
 		}
 		else if (ButtonSet5H.checked == true)
 		{
 			System.Gadget.Settings.writeString("chkButton", "ButtonSet=Five_H");
 		}
 		else
 		{
 			System.Gadget.Settings.writeString("chkButton", "ButtonSet=Five_S");
		}

		if (chkForceSleep.checked == true)
		{
			System.Gadget.Settings.writeString("ForceSleep", "ForceSleep=ON");
		}
		else
		{
			System.Gadget.Settings.writeString("ForceSleep", "ForceSleep=OFF");
		}

		if (chkAutoLoad.checked == true)
	    {
		System.Gadget.Settings.writeString("autoLD", "Repeat=ON");
		System.Gadget.Settings.writeString("chkAtLD", "yes");
		}
		else
		{
		System.Gadget.Settings.writeString("autoLD", "Repeat=OFF");
		System.Gadget.Settings.writeString("chkAtLD", "no");
		}

		if (chkShutdown.checked == true)
	    {
		System.Gadget.Settings.writeString("chkShut", "yes");
		System.Gadget.Settings.writeString("chkRest", "no");
		System.Gadget.Settings.writeString("chkHibe", "no");
		System.Gadget.Settings.writeString("chkLogoff", "no");
        System.Gadget.Settings.writeString("chkLock", "no");
		System.Gadget.Settings.writeString("chkSlee", "no");
		System.Gadget.Settings.writeString("action", "Action=shutdown");
		System.Gadget.Settings.writeString("Hours", Hours.value);
		System.Gadget.Settings.writeString("Minutes", Minutes.value);
		saveSettings();
		}
		 else if (chkRestart.checked == true)
	    {
	    System.Gadget.Settings.writeString("chkRest", "yes");
	    System.Gadget.Settings.writeString("chkShut", "no");
		System.Gadget.Settings.writeString("chkHibe", "no");
		System.Gadget.Settings.writeString("chkLogoff", "no");
		System.Gadget.Settings.writeString("chkLock", "no");
		System.Gadget.Settings.writeString("chkSlee", "no");
		System.Gadget.Settings.writeString("action", "Action=restart");
		System.Gadget.Settings.writeString("Hours", Hours.value);
		System.Gadget.Settings.writeString("Minutes", Minutes.value);
		saveSettings();
	    }
	     else  if (chkHibernation.checked == true)
	    {
	    System.Gadget.Settings.writeString("chkHibe", "yes");
     	System.Gadget.Settings.writeString("chkShut", "no");
		System.Gadget.Settings.writeString("chkRest", "no");
		System.Gadget.Settings.writeString("chkLogoff", "no");
		System.Gadget.Settings.writeString("chkLock", "no");
		System.Gadget.Settings.writeString("chkSlee", "no");
		System.Gadget.Settings.writeString("action", "Action=hibernation");
		System.Gadget.Settings.writeString("Hours", Hours.value);
		System.Gadget.Settings.writeString("Minutes", Minutes.value);
		saveSettings();
	    }
	     else  if (chkLogoff.checked == true)
	    {
	    System.Gadget.Settings.writeString("chkLogoff", "yes");
	    System.Gadget.Settings.writeString("chkLock", "no");
	    System.Gadget.Settings.writeString("chkHibe", "no");
     	System.Gadget.Settings.writeString("chkShut", "no");
		System.Gadget.Settings.writeString("chkRest", "no");
		System.Gadget.Settings.writeString("chkSlee", "no");
		System.Gadget.Settings.writeString("action", "Action=logoff");
		System.Gadget.Settings.writeString("Hours", Hours.value);
		System.Gadget.Settings.writeString("Minutes", Minutes.value);
		saveSettings();
	    }
	     else  if (chkLock.checked == true)
	    {
	    System.Gadget.Settings.writeString("chkLogoff", "no");
	    System.Gadget.Settings.writeString("chkLock", "yes");
	    System.Gadget.Settings.writeString("chkHibe", "no");
     	System.Gadget.Settings.writeString("chkShut", "no");
		System.Gadget.Settings.writeString("chkRest", "no");
		System.Gadget.Settings.writeString("chkSlee", "no");
		System.Gadget.Settings.writeString("action", "Action=lockon");
		System.Gadget.Settings.writeString("Hours", Hours.value);
		System.Gadget.Settings.writeString("Minutes", Minutes.value);
		saveSettings();
	    }
	     else  if (chkSleep.checked == true)
	    {
	    System.Gadget.Settings.writeString("chkLogoff", "no");
	    System.Gadget.Settings.writeString("chkLock", "no");
	    System.Gadget.Settings.writeString("chkHibe", "no");
     	System.Gadget.Settings.writeString("chkShut", "no");
		System.Gadget.Settings.writeString("chkRest", "no");
		System.Gadget.Settings.writeString("chkSlee", "yes");
		System.Gadget.Settings.writeString("action", "Action=suspend");
		System.Gadget.Settings.writeString("Hours", Hours.value);
		System.Gadget.Settings.writeString("Minutes", Minutes.value);
		saveSettings();
	    }
	     else
	    {
     	System.Gadget.Settings.writeString("Hours", "");
      	System.Gadget.Settings.writeString("Minutes", "");
      	System.Gadget.Settings.writeString("action", "Action=none");
      	}
	   System.Gadget.Settings.writeString("CurrSkin", CurrSkin);
	   saveINI();

	}
	event.cancel = false;
}

function NextSkin()
{
	if (CurrSkin >= 41)
	{
		CurrSkin = 0;
	}
	else
	{
		CurrSkin += 1;
	}
	ShowSkin();
}

function PreviousSkin()
{
	if (CurrSkin <= 0)
	{
		CurrSkin = 41;
	}
	else
	{
		CurrSkin -= 1;
	}
	ShowSkin();
}

function ShowSkin()
{
	SkinPreview.src = "skins/" + Skins[CurrSkin] + ".png" ;
}


//=============================== Quick Bar Icons =========================================

function CreateShutdown()
{
var WshShell = new ActiveXObject("WScript.Shell");
fso = new ActiveXObject("Scripting.FileSystemObject");
var path = System.Gadget.path + "\\core\\Shutdown.lnk";
str = WshShell.SpecialFolders("AppData") + "\\Microsoft\\Internet Explorer\\Quick Launch\\";
fso.CopyFile (path, str);
var path = System.Gadget.path + "\\images\\shutdown.ico";
str = WshShell.SpecialFolders("AppData") + "\\Microsoft\\";
fso.CopyFile (path, str);
WshShell.Popup("Shutdown shortcut has been added");
}
function CreateHibernation()
{
var WshShell = new ActiveXObject("WScript.Shell");
fso = new ActiveXObject("Scripting.FileSystemObject");
var path = System.Gadget.path + "\\core\\Hibernation.lnk";
str = WshShell.SpecialFolders("AppData") + "\\Microsoft\\Internet Explorer\\Quick Launch\\";
fso.CopyFile (path, str);
var path = System.Gadget.path + "\\images\\hibernation.ico";
str = WshShell.SpecialFolders("AppData") + "\\Microsoft\\";
fso.CopyFile (path, str);
WshShell.Popup("Hibernation shortcut has been added");
}
function CreateRestart()
{
var WshShell = new ActiveXObject("WScript.Shell");
fso = new ActiveXObject("Scripting.FileSystemObject");
var path = System.Gadget.path + "\\core\\Restart.lnk";
str = WshShell.SpecialFolders("AppData") + "\\Microsoft\\Internet Explorer\\Quick Launch\\";
fso.CopyFile (path, str);
var path = System.Gadget.path + "\\images\\restart.ico";
str = WshShell.SpecialFolders("AppData") + "\\Microsoft\\";
fso.CopyFile (path, str);
WshShell.Popup("Restart shortcut has been added");
}
function CreateLockOn()
{
var WshShell = new ActiveXObject("WScript.Shell");
fso = new ActiveXObject("Scripting.FileSystemObject");
var path = System.Gadget.path + "\\core\\LockOn.lnk";
str = WshShell.SpecialFolders("AppData") + "\\Microsoft\\Internet Explorer\\Quick Launch\\";
fso.CopyFile (path, str);
var path = System.Gadget.path + "\\images\\lockon.ico";
str = WshShell.SpecialFolders("AppData") + "\\Microsoft\\";
fso.CopyFile (path, str);
WshShell.Popup("LockOn shortcut has been added");
}
function CreateSleep()
{
var WshShell = new ActiveXObject("WScript.Shell");
fso = new ActiveXObject("Scripting.FileSystemObject");
var path = System.Gadget.path + "\\core\\Suspend.lnk";
str = WshShell.SpecialFolders("AppData") + "\\Microsoft\\Internet Explorer\\Quick Launch\\";
fso.CopyFile (path, str);
var path = System.Gadget.path + "\\images\\suspend.ico";
str = WshShell.SpecialFolders("AppData") + "\\Microsoft\\";
fso.CopyFile (path, str);
WshShell.Popup("Suspend shortcut has been added");
}
function CreateLogoff()
{
var WshShell = new ActiveXObject("WScript.Shell");
fso = new ActiveXObject("Scripting.FileSystemObject");
var path = System.Gadget.path + "\\core\\LogOff.lnk";
str = WshShell.SpecialFolders("AppData") + "\\Microsoft\\Internet Explorer\\Quick Launch\\";
fso.CopyFile (path, str);
var path = System.Gadget.path + "\\images\\logoff.ico";
str = WshShell.SpecialFolders("AppData") + "\\Microsoft\\";
fso.CopyFile (path, str);
WshShell.Popup("LogOff shortcut has been added");
}
function CreateForceSleep()
{
var WshShell = new ActiveXObject("WScript.Shell");
fso = new ActiveXObject("Scripting.FileSystemObject");
var path = System.Gadget.path + "\\core\\ForceSleep.lnk";
str = WshShell.SpecialFolders("AppData") + "\\Microsoft\\Internet Explorer\\Quick Launch\\";
fso.CopyFile (path, str);
var path = System.Gadget.path + "\\images\\forcesleep.ico";
str = WshShell.SpecialFolders("AppData") + "\\Microsoft\\";
fso.CopyFile (path, str);
var path = System.Gadget.path + "\\ForceSleep.cmd";
str = WshShell.SpecialFolders("AppData") + "\\Microsoft\\";
fso.CopyFile (path, str);
WshShell.Popup("ForceSleep shortcut has been added");
}

function ClearQLIcons()
{
var WshShell = new ActiveXObject("WScript.Shell");
fso = new ActiveXObject("Scripting.FileSystemObject");
//shut
var dFile = WshShell.SpecialFolders("AppData") + "\\Microsoft\\Internet Explorer\\Quick Launch\\Shutdown.lnk";
if (fso.FileExists(dFile)) {fso.DeleteFile(dFile, true)}
var dFile = WshShell.SpecialFolders("AppData") + "\\Microsoft\\shutdown.ico";
if (fso.FileExists(dFile)) {fso.DeleteFile(dFile, true)}
//hib
var dFile = WshShell.SpecialFolders("AppData") + "\\Microsoft\\Internet Explorer\\Quick Launch\\Hibernation.lnk";
if (fso.FileExists(dFile)) {fso.DeleteFile(dFile, true)}
var dFile = WshShell.SpecialFolders("AppData") + "\\Microsoft\\hibernation.ico";
if (fso.FileExists(dFile)) {fso.DeleteFile(dFile, true)}
//rest
var dFile = WshShell.SpecialFolders("AppData") + "\\Microsoft\\Internet Explorer\\Quick Launch\\Restart.lnk";
if (fso.FileExists(dFile)) {fso.DeleteFile(dFile, true)}
var dFile = WshShell.SpecialFolders("AppData") + "\\Microsoft\\restart.ico";
if (fso.FileExists(dFile)) {fso.DeleteFile(dFile, true)}
//lock
var dFile = WshShell.SpecialFolders("AppData") + "\\Microsoft\\Internet Explorer\\Quick Launch\\LockOn.lnk";
if (fso.FileExists(dFile)) {fso.DeleteFile(dFile, true)}
var dFile = WshShell.SpecialFolders("AppData") + "\\Microsoft\\lockon.ico";
if (fso.FileExists(dFile)) {fso.DeleteFile(dFile, true)}
//sleep/susp
var dFile = WshShell.SpecialFolders("AppData") + "\\Microsoft\\Internet Explorer\\Quick Launch\\Suspend.lnk";
if (fso.FileExists(dFile)) {fso.DeleteFile(dFile, true)}
var dFile = WshShell.SpecialFolders("AppData") + "\\Microsoft\\suspend.ico";
if (fso.FileExists(dFile)) {fso.DeleteFile(dFile, true)}
//logoff
var dFile = WshShell.SpecialFolders("AppData") + "\\Microsoft\\Internet Explorer\\Quick Launch\\LogOff.lnk";
if (fso.FileExists(dFile)) {fso.DeleteFile(dFile, true)}
var dFile = WshShell.SpecialFolders("AppData") + "\\Microsoft\\logoff.ico";
if (fso.FileExists(dFile)) {fso.DeleteFile(dFile, true)}
//FS
var dFile = WshShell.SpecialFolders("AppData") + "\\Microsoft\\Internet Explorer\\Quick Launch\\ForceSleep.lnk";
if (fso.FileExists(dFile)) {fso.DeleteFile(dFile, true)}
var dFile = WshShell.SpecialFolders("AppData") + "\\Microsoft\\forcesleep.ico";
if (fso.FileExists(dFile)) {fso.DeleteFile(dFile, true)}
var dFile = WshShell.SpecialFolders("AppData") + "\\Microsoft\\ForceSleep.cmd";
if (fso.FileExists(dFile)) {fso.DeleteFile(dFile, true)}

WshShell.Popup("Shortcuts and Icons have been deleted");
}
//=================================== Direct Actions ======================================
function ImgShutdown_onclick()
{
System.Gadget.Flyout.file = "fl_shutdown.html";
System.Gadget.Flyout.show = true;
}
function ImgHibernation_onclick()
{
System.Gadget.Flyout.file = "fl_hibernation.html";
System.Gadget.Flyout.show = true;
}
function ImgRestart_onclick()
{
System.Gadget.Flyout.file = "fl_restart.html";
System.Gadget.Flyout.show = true;
}
function ImgSleep_onclick()
{
 if (System.Gadget.Settings.readString("ForceSleep") == "ForceSleep=ON")
 {
	System.Gadget.Flyout.file = "fl_sleep.html";
	System.Gadget.Flyout.show = true;
 }
 else
 {
	System.Gadget.Flyout.file = "fl_suspend.html";
	System.Gadget.Flyout.show = true;
 }
}
function ImgLogOff_onclick()
{
System.Gadget.Flyout.file = "fl_logoff.html";
System.Gadget.Flyout.show = true;
}
function hide()
{
    System.Gadget.Flyout.show = false;
}
//================================== Settings Checks ======================================
function enableSet()
 {
if (chkShutdown.checked == true || chkRestart.checked == true || chkHibernation.checked == true || chkLogoff.checked == true || chkSleep.checked == true || chkLock.checked == true)
{
Hours1.disabled = false
Minutes1.disabled = false
Hours.disabled = false
Minutes.disabled = false
chkAutoLoad.disabled = false
}
else
{
Hours1.disabled = true
Minutes1.disabled = true
Hours.disabled = true
Minutes.disabled = true
chkAutoLoad.disabled = true
}
}
//==================================== Buttons ============================================
function enableButtonSet()
{
var ButSet = System.Gadget.Settings.readString("chkButton");
if (ButSet == "ButtonSet=Six")
{
Buttons6.style.visibility = "visible";
Buttons5.style.visibility = "hidden";
ImgHiber5b.style.visibility = "hidden";
ImgSuspend5b.style.visibility = "hidden";
}
else if (ButSet == "ButtonSet=Five_H")
{
Buttons6.style.visibility = "hidden";
Buttons5.style.visibility = "visible";
ImgHiber5b.style.visibility = "visible";
ImgSuspend5b.style.visibility = "hidden";
}
else
{
Buttons6.style.visibility = "hidden";
Buttons5.style.visibility = "visible";
ImgHiber5b.style.visibility = "hidden";
ImgSuspend5b.style.visibility = "visible";
}
}
//================================== Force Sleep ==========================================
function enableFScheck()
{
if (System.Gadget.Settings.readString("ForceSleep") == "ForceSleep=ON")
{
ImgFS.style.visibility = "visible";
System.Gadget.Settings.writeString("chkFrSl", "yes");
}
else
{
ImgFS.style.visibility = "hidden";
System.Gadget.Settings.writeString("chkFrSl", "no");
}
}
function enableSysHibernation()
{
var oShell = new ActiveXObject("WScript.Shell");
oShell.Run("powercfg /h on");
}
function disableSysHibernation()
{
var oShell = new ActiveXObject("WScript.Shell");
oShell.Run("powercfg /h off");
}
function startForceSleep()
{
 /* «خواب اجباری» قدیمی یک runsleep.bat می‌ساخت که ForceSleep.cmd را اجرا
    می‌کرد؛ آن اسکریپت اول `powercfg /h off` می‌زد (تا SetSuspendState خواب
    برود نه هایبرنیت) و آخرش دوباره `powercfg /h on` ✗ اگر وسط کار قطع
    می‌شد، هایبرنیتِ سیستم خاموش می‌ماند — احتمالاً همین باعث شده بود
    هایبرنیت روی این سیستم خاموش باشد. حالا خودِ هاب (power.run) با
    SetSuspendState(0,1,0) خوابِ S3 می‌رود؛ نه فایلِ موقت، نه دست‌زدن به
    تنظیم هایبرنیت. */
 asrRun("sleep", "rundll32.exe powrprof.dll,SetSuspendState");
}

//=============================== Save / Load Settings ====================================
function saveSettings()
{
var gadgetPath = System.Gadget.path;
var oFSO = new ActiveXObject("Scripting.FileSystemObject");
var sFilename = gadgetPath + "\\settings.asr";
if (oFSO.FileExists(sFilename))
{
oFSO.DeleteFile(sFilename, true)
}
var oFile = oFSO.CreateTextFile(sFilename, true);
oFile.WriteLine("AutoSutdown Restyled v.2.5 Settings");
oFile.WriteLine("Time(hh-mm):");
oFile.WriteLine(System.Gadget.Settings.readString("Hours"));
oFile.WriteLine(System.Gadget.Settings.readString("Minutes"));
oFile.WriteLine(System.Gadget.Settings.readString("action"));
oFile.WriteLine(System.Gadget.Settings.readString("autoLD"));
oFile.Close();
}

function saveINI()
{
var gadgetPath = System.Gadget.path;
var oFSO = new ActiveXObject("Scripting.FileSystemObject");
var sFilename = gadgetPath + "\\asr.ini";
if (oFSO.FileExists(sFilename))
{
oFSO.DeleteFile(sFilename, true)
}
var oFile = oFSO.CreateTextFile(sFilename, true);
oFile.WriteLine("AutoSutdown Restyled v.2.5 INI");
oFile.WriteLine(System.Gadget.Settings.readString("chkButton"));
oFile.WriteLine("Current Skin:");
oFile.WriteLine(System.Gadget.Settings.readString("CurrSkin"));
oFile.WriteLine(System.Gadget.Settings.readString("ForceSleep"));
oFile.Close();
}

function getSettings()
{
var gadgetPath = System.Gadget.path;
var oFSO = new ActiveXObject("Scripting.FileSystemObject");
var sFilename = gadgetPath + "\\settings.asr";
var dExists = oFSO.FileExists(gadgetPath+"\\settings.asr");
	if (dExists)
	{
	var defaultFile = oFSO.OpenTextFile(gadgetPath+"\\settings.asr", 1, false);
	var WHeader = defaultFile.ReadLine();
	var WSpase = defaultFile.ReadLine();
	var WHour = defaultFile.ReadLine();
	var WMinute = defaultFile.ReadLine();
	var WAction = defaultFile.ReadLine();
	var WAutoLD = defaultFile.ReadLine();
        System.Gadget.Settings.writeString("Hours", WHour);
		System.Gadget.Settings.writeString("Minutes", WMinute);
		System.Gadget.Settings.writeString("action", WAction);
		System.Gadget.Settings.writeString("autoLD", WAutoLD);

		if (WAutoLD == "Repeat=ON")
	    {
		System.Gadget.Settings.writeString("chkAtLD", "yes");
		}
		else
		 {
		System.Gadget.Settings.writeString("chkAtLD", "no");
		}

		if (WAction == "Action=shutdown")
	    {
		System.Gadget.Settings.writeString("chkShut", "yes");
		}
		else if (WAction == "Action=hibernation")
		 {
		System.Gadget.Settings.writeString("chkHibe", "yes");
		}
		else if (WAction == "Action=restart")
		 {
		System.Gadget.Settings.writeString("chkRest", "yes");
		}
        else if (WAction == "Action=lockon")
		 {
		System.Gadget.Settings.writeString("chkLock", "yes");
		}
		else if (WAction == "Action=logoff")
		 {
		System.Gadget.Settings.writeString("chkLogoff", "yes");
		}
        else if (WAction == "Action=suspend")
		 {
		System.Gadget.Settings.writeString("chkSlee", "yes");
		}
		defaultFile.Close();
		loadSettings.style.visibility = "hidden";
        init()
	}
	else
    {
        var WshShell = new ActiveXObject("WScript.Shell");
        WshShell.Popup("Settings are not Available");
	}
}

function getINI()
{
var gadgetPath = System.Gadget.path;
var oFSO = new ActiveXObject("Scripting.FileSystemObject");
var sFilename = gadgetPath + "\\asr.ini";
var dExists = oFSO.FileExists(gadgetPath+"\\asr.ini");
	if (dExists)
	{
	var defaultFile = oFSO.OpenTextFile(gadgetPath+"\\asr.ini", 1, false);
	var WHeader = defaultFile.ReadLine();
	var WButton = defaultFile.ReadLine();
	var WSpace = defaultFile.ReadLine();
	var WCurrSkin = defaultFile.ReadLine();
	var WForceSL = defaultFile.ReadLine();
	/* فقط مقدارهای واقعی نوشته شوند. فایل asr.ini ناقص/تک‌خطی است و
	   ReadLine برای خطوط نبوده رشتهٔ خالی می‌دهد؛ نوشتن آن «پوسته»ی
	   ذخیره‌شدهٔ کاربر را پاک می‌کرد و تغییر تم هیچ‌وقت نمی‌ماند. */
	if (WButton != null && String(WButton) != "") System.Gadget.Settings.writeString("chkButton", WButton);
	if (WCurrSkin != null && String(WCurrSkin) != "") System.Gadget.Settings.writeString("CurrSkin", WCurrSkin);
	if (WForceSL != null && String(WForceSL) != "") System.Gadget.Settings.writeString("ForceSleep", WForceSL);
	defaultFile.Close();
	}
	else
    {
        System.Gadget.Settings.writeString("chkButton", "ButtonSet=Five_S");
		System.Gadget.Settings.writeString("CurrSkin", "");
		System.Gadget.Settings.writeString("ForceSleep", "ForceSleep=OFF");
	}
}
//END