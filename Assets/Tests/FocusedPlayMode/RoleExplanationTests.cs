using System.Collections;
using LazyKickers.Core;
using LazyKickers.Simulation;
using LazyKickers.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace LazyKickers.Tests
{
    public sealed class RoleExplanationTests
    {
        GameObject owner;
        [UnityTearDown] public IEnumerator Cleanup()
        {
            if(owner!=null)Object.Destroy(owner);
            var canvas=Object.FindAnyObjectByType<UiNavigation>();if(canvas!=null)Object.Destroy(canvas.gameObject);
            if(EventSystem.current!=null)Object.Destroy(EventSystem.current.gameObject);
            yield return null;
        }
        [UnityTest] public IEnumerator FocusingAndClosingEachRoleKeepsThePurchaseGridAndFocusUsable()
        {
            var state=new GameState{tutorialAllSkipped=true};state.settings.masterVolume=0;
            var session=new GameSession(GameConfig.Load(),state);
            owner=new GameObject("Role explanation interaction test");owner.AddComponent<GamePresentation>().Initialize(GameConfig.Load(),session);
            yield return null;Canvas.ForceUpdateCanvases();
            var grid=GameObject.Find("TeamScroll").GetComponentInChildren<GridLayoutGroup>();
            float initialHeight=grid.cellSize.y;
            for(int role=0;role<4;role++)
            {
                var info=GameObject.Find("RoleInfo"+role);
                EventSystem.current.SetSelectedGameObject(info);
                yield return null;yield return null;
                var back=GameObject.Find("CloseRoleDetails").GetComponent<Button>();
                Assert.That(EventSystem.current.currentSelectedGameObject,Is.EqualTo(back.gameObject),"Opening from focus must transfer focus after the selection event");
                back.onClick.Invoke();yield return null;Canvas.ForceUpdateCanvases();
                Assert.That(GameObject.Find("TeamScroll"),Is.Not.Null,"Returning must restore the purchase list");
                Assert.That(grid.cellSize.y,Is.EqualTo(initialHeight),"Explanations must not enlarge every purchase card");
                Assert.That(EventSystem.current.currentSelectedGameObject,Is.EqualTo(info),"Returning must not re-open the explanation");
                var scroll=info.GetComponentInParent<ScrollRect>();var bounds=RectTransformUtility.CalculateRelativeRectTransformBounds(scroll.viewport,info.transform);
                Assert.That(bounds.min.y,Is.GreaterThanOrEqualTo(scroll.viewport.rect.yMin-2));
                Assert.That(bounds.max.y,Is.LessThanOrEqualTo(scroll.viewport.rect.yMax+2));
                // Submitting the returned button is the actual Enter path, not another focus change.
                ExecuteEvents.Execute(info,new BaseEventData(EventSystem.current),ExecuteEvents.submitHandler);
                yield return null;
                GameObject.Find("CloseRoleDetails").GetComponent<Button>().onClick.Invoke();yield return null;
            }
            Assert.That(state.coins,Is.Zero);Assert.That(state.paidHires,Is.EqualTo(new[]{0,0,0,0}));
        }
    }
}
