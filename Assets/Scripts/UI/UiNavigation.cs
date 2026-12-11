using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

namespace LazyKickers.UI
{
    public sealed class UiNavigation : MonoBehaviour
    {
        public Func<Transform> ScopeProvider;
        readonly List<UnityEngine.UI.Selectable> items=new List<UnityEngine.UI.Selectable>(64);
        GameObject pendingSelection;
        RectTransform safeAreaRoot;
        public void SetSafeArea(RectTransform root)
        {
            safeAreaRoot = root;
            UpdateSafeArea();
        }
        void UpdateSafeArea()
        {
            if (safeAreaRoot == null || Screen.width <= 0 || Screen.height <= 0) return;
            Rect safe = Screen.safeArea;
            if (safe.width <= 0 || safe.height <= 0) return;
            Vector2 min = new Vector2(safe.xMin / Screen.width, safe.yMin / Screen.height);
            Vector2 max = new Vector2(safe.xMax / Screen.width, safe.yMax / Screen.height);
            if (safeAreaRoot.anchorMin == min && safeAreaRoot.anchorMax == max) return;
            safeAreaRoot.anchorMin = min;
            safeAreaRoot.anchorMax = max;
            safeAreaRoot.offsetMin = safeAreaRoot.offsetMax = Vector2.zero;
        }
        public void RequestFocus(GameObject target)
        {
            if(EventSystem.current==null)return;
            if(EventSystem.current.alreadySelecting)pendingSelection=target;
            else EventSystem.current.SetSelectedGameObject(target);
        }
        Transform Scope=>ScopeProvider?.Invoke()??transform;
        void Collect()
        {
            items.Clear();Scope.GetComponentsInChildren(false,items);
            for(int i=items.Count-1;i>=0;i--)if(!items[i].IsActive()||!items[i].IsInteractable())items.RemoveAt(i);
        }
        public void MoveFocus(int direction)
        {
            if(EventSystem.current==null)return;Collect();if(items.Count==0)return;
            var selected=EventSystem.current.currentSelectedGameObject;
            int index=items.FindIndex(item=>item.gameObject==selected);
            index=index<0?(direction>0?0:items.Count-1):(index+direction+items.Count)%items.Count;
            EventSystem.current.SetSelectedGameObject(items[index].gameObject);Reveal(items[index].transform);
        }
        public static void Reveal(Transform selected)
        {
            var scroll=selected.GetComponentInParent<UnityEngine.UI.ScrollRect>();
            if(scroll==null||scroll.content==null||scroll.viewport==null)return;
            Canvas.ForceUpdateCanvases();
            var bounds=RectTransformUtility.CalculateRelativeRectTransformBounds(scroll.viewport,selected);
            var visible=scroll.viewport.rect;var p=scroll.content.anchoredPosition;
            if(bounds.min.y<visible.yMin)p.y+=visible.yMin-bounds.min.y+8;
            else if(bounds.max.y>visible.yMax)p.y-=bounds.max.y-visible.yMax+8;
            p.y=Mathf.Clamp(p.y,0,Mathf.Max(0,scroll.content.rect.height-visible.height));
            scroll.StopMovement();scroll.content.anchoredPosition=p;
        }
        void LateUpdate()
        {
            UpdateSafeArea();
            if(EventSystem.current==null)return;
            if(pendingSelection!=null)
            {
                var target=pendingSelection;pendingSelection=null;
                if(target.activeInHierarchy&&target.transform.IsChildOf(Scope))
                {EventSystem.current.SetSelectedGameObject(target);Reveal(target.transform);}
            }
            EventSystem.current.sendNavigationEvents=false;
            if(!WindowInput.Active)return;
            if(Input.GetKeyDown(KeyCode.Tab)){MoveFocus(Input.GetKey(KeyCode.LeftShift)||Input.GetKey(KeyCode.RightShift)?-1:1);return;}
            var selected=EventSystem.current.currentSelectedGameObject;
            if(selected!=null && (!selected.activeInHierarchy || !selected.transform.IsChildOf(Scope)))
            {EventSystem.current.SetSelectedGameObject(null);selected=null;}
            if(selected==null)return;
            var selectable=selected.GetComponent<UnityEngine.UI.Selectable>();
            if(selectable==null||!selectable.IsInteractable())return;
            var slider=selected.GetComponent<UnityEngine.UI.Slider>();
            if(slider!=null)
            {
                if(Input.GetKeyDown(KeyCode.LeftArrow))slider.value-=.05f;
                if(Input.GetKeyDown(KeyCode.RightArrow))slider.value+=.05f;
            }
            var scrollbar=selected.GetComponent<UnityEngine.UI.Scrollbar>();
            if(scrollbar!=null)
            {
                if(Input.GetKeyDown(KeyCode.UpArrow))scrollbar.value+=.1f;
                if(Input.GetKeyDown(KeyCode.DownArrow))scrollbar.value-=.1f;
            }
            if(Input.GetKeyDown(KeyCode.Return)||Input.GetKeyDown(KeyCode.KeypadEnter))
                ExecuteEvents.Execute(selected,new BaseEventData(EventSystem.current),ExecuteEvents.submitHandler);
        }
    }
    public sealed class UiFocusOutline : MonoBehaviour,ISelectHandler,IDeselectHandler
    {
        UnityEngine.UI.Outline outline;
        public void Initialize()
        {
            outline=gameObject.AddComponent<UnityEngine.UI.Outline>();outline.effectColor=new Color(1,.81f,.35f);
            outline.effectDistance=new Vector2(2,-2);outline.useGraphicAlpha=false;outline.enabled=false;
        }
        public void OnSelect(BaseEventData data)
        {
            if (Application.isMobilePlatform) return;
            if (data is PointerEventData pointer && pointer.pointerId >= 0) return;
            if(outline!=null)outline.enabled=true;UiNavigation.Reveal(transform);
        }
        public void OnDeselect(BaseEventData data){if(outline!=null)outline.enabled=false;}
        void OnDisable(){if(outline!=null)outline.enabled=false;}
    }
}
