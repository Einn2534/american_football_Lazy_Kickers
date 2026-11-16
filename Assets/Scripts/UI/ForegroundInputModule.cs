using UnityEngine.EventSystems;

namespace LazyKickers.UI
{
    public sealed class ForegroundInputModule : StandaloneInputModule
    {
        void Update()
        {
            if(!WindowInput.Active&&m_PointerData.Count>0)CancelInteraction();
        }
        public void CancelInteraction()
        {
            foreach(var pointer in m_PointerData.Values)
            {
                ExecuteEvents.Execute(pointer.pointerPress,pointer,ExecuteEvents.pointerUpHandler);
                if(pointer.dragging)ExecuteEvents.Execute(pointer.pointerDrag,pointer,ExecuteEvents.endDragHandler);
                pointer.eligibleForClick=false;pointer.dragging=false;pointer.pointerPress=null;pointer.rawPointerPress=null;pointer.pointerDrag=null;
            }
            base.DeactivateModule();
        }
        public override bool ShouldActivateModule()=>WindowInput.Active&&base.ShouldActivateModule();
        public override void Process(){if(WindowInput.Active)base.Process();}
    }
}
