#if UNITY_EDITOR || LAZYKICKERS_QA
using System;
using System.IO;
using UnityEngine;
using UnityEngine.EventSystems;

namespace LazyKickers.UI
{
    public sealed class QaTitleProbe : MonoBehaviour
    {
        static bool Flag(string key)=>Array.IndexOf(Environment.GetCommandLineArgs(),key)>=0;
        public static bool Requested=>Flag("-qaInspectTitle");
        bool reset,newRequested,confirmationCaptured,captured;
        double began;
        string directory;
        ProfileHost host;
        public void Initialize(ProfileHost value)
        {
            if(QaStartup.ProfileDirectory==null)throw new ArgumentException("Title inspection requires an isolated verification profile");
            host=value;reset=Flag("-qaConfirmReset");began=Time.realtimeSinceStartupAsDouble;
            var args=Environment.GetCommandLineArgs();int n=Array.IndexOf(args,"-qaEvidenceDirectory");
            if(n<0 || n+1>=args.Length)throw new ArgumentException("Title inspection requires an evidence directory");
            directory=args[n+1];Directory.CreateDirectory(directory);
            Debug.Log("QA_TITLE_STATE status="+host.Loaded?.status+" duplicate="+host.Duplicate+" canContinue="+host.CanContinue);
        }
        void Update()
        {
            double elapsed=Time.realtimeSinceStartupAsDouble-began;
            if(!captured && elapsed>=.5)
            {
                captured=true;ScreenCapture.CaptureScreenshot(Path.Combine(directory,"save-inspection.png"));
                File.WriteAllText(Path.Combine(directory,"title-preferences.json"),JsonUtility.ToJson(host.Preferences,true));
                File.WriteAllText(Path.Combine(directory,"title-screen.json"),"{\"width\":"+Screen.width+",\"height\":"+Screen.height+"}");
            }
            if(!reset){if(elapsed>=1.5)InvokeButton(Flag("-qaContinueAfterInspect")?"Continue":"Quit");return;}
            if(!newRequested && elapsed>=1){newRequested=true;InvokeButton("NewGame");}
            if(!confirmationCaptured && elapsed>=1.3)
            {
                confirmationCaptured=true;ScreenCapture.CaptureScreenshot(Path.Combine(directory,"reset-confirmation.png"));
                if(EventSystem.current.currentSelectedGameObject?.name!="CancelNewGame")Debug.LogError("QA_FAILURE: 新規開始の初期選択が戻るではありません。");
            }
            if(elapsed>=2)InvokeButton("ConfirmNewGame");
        }
        void InvokeButton(string name)
        {
            var obj=GameObject.Find(name);var button=obj==null?null:obj.GetComponent<UnityEngine.UI.Button>();
            if(button==null || !button.IsInteractable()){Debug.LogError("QA_FAILURE: title action unavailable "+name);return;}
            Debug.Log("QA_INPUT source=automatic-ui-event action="+name);button.onClick.Invoke();
        }
    }
}
#endif
