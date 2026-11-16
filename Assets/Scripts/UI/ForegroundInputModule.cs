using UnityEngine.EventSystems;

namespace LazyKickers.UI
{
    public sealed class ForegroundInputModule : StandaloneInputModule
    {
        public override bool ShouldActivateModule()=>WindowInput.Active&&base.ShouldActivateModule();
        public override void Process(){if(WindowInput.Active)base.Process();}
    }
}
