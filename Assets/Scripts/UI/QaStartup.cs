#if UNITY_EDITOR || LAZYKICKERS_QA
using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace LazyKickers.UI
{
    // 検証Player専用。通常のUIイベントを呼び、時刻・価格・入金・進行を変更しない。
    public sealed class QaStartup : MonoBehaviour
    {
        public static bool Enabled => Array.IndexOf(Environment.GetCommandLineArgs(), "-qaStart") >= 0;
        GamePresentation game;
        string directory;
        bool capturedFirst, capturedEnd, firstBallReported;
        public static IEnumerator StartNewGame(UnityEngine.UI.Button button)
        {
            yield return null;
            Debug.Log("QA_INPUT source=automatic-ui-event action=NewGame");
            button.onClick.Invoke();
        }
        public void Initialize(GamePresentation presentation)
        {
            game=presentation;
            var args=Environment.GetCommandLineArgs(); int index=Array.IndexOf(args,"-qaEvidenceDirectory");
            directory=index >= 0 && index+1 < args.Length ? args[index+1] : Path.Combine(Application.persistentDataPath,"qa-evidence");
            Directory.CreateDirectory(directory);
        }
        void Update()
        {
            if (game == null) return;
            if (!firstBallReported && game.Simulation.ActiveAttackCount > 0)
            {
                firstBallReported=true;
                Debug.Log("QA_FIRST_BALL wall="+game.WallSeconds.ToString("F3",System.Globalization.CultureInfo.InvariantCulture)+" sim="+game.Simulation.Seconds.ToString("F3",System.Globalization.CultureInfo.InvariantCulture));
            }
            if (!capturedFirst && game.Simulation.State.lifetimeTD > 0)
            {
                capturedFirst=true; StartCoroutine(CaptureAfterUiRefresh("first-td.png"));
            }
            if (!capturedEnd && game.WallSeconds >= 600)
            {
                capturedEnd=true; StartCoroutine(CaptureAfterUiRefresh("ten-minutes.png"));
            }
            if (game.WallSeconds >= 605) Application.Quit();
        }
        IEnumerator CaptureAfterUiRefresh(string name)
        {
            yield return new WaitForSecondsRealtime(.3f);
            ScreenCapture.CaptureScreenshot(Path.Combine(directory,name));
            Debug.Log("QA_SCREENSHOT path="+Path.Combine(directory,name));
        }
    }
}
#endif
