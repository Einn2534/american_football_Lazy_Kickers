using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace LazyKickers.UI
{
    public sealed class FocusExplanation : MonoBehaviour,ISelectHandler
    {
        public Action Open;
        public void OnSelect(BaseEventData data)=>Open?.Invoke();
    }
}
