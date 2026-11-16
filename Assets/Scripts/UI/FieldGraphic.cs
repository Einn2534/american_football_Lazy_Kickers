using LazyKickers.Simulation;
using UnityEngine;

namespace LazyKickers.UI
{
    public sealed class FieldGraphic : UnityEngine.UI.Graphic
    {
        public FootballSimulation Simulation { get; set; }
        public float Interpolation;
        protected override void OnPopulateMesh(UnityEngine.UI.VertexHelper mesh)
        {
            mesh.Clear(); Rect area = rectTransform.rect;
            AddRect(mesh, area.xMin, area.yMin, area.width, area.height, new Color(.06f,.29f,.21f));
            AddRect(mesh, area.xMax-area.width*.05f, area.yMin, area.width*.05f, area.height, new Color(.08f,.44f,.46f));
            for (int i = 1; i < 10; i++) AddRect(mesh, area.xMin+area.width*i/10, area.yMin, 1.5f, area.height, new Color(1,1,1,.25f));
            for (int i = 1; i < 3; i++) AddRect(mesh, area.xMin, area.yMin+area.height*i/3, area.width, 1.5f, new Color(1,1,1,.35f));
            if (Simulation == null) return;
            for (int i = 0; i < Simulation.AgentCount; i++)
            {
                var a = Simulation.Agents[i];
                float x = area.xMin + (float)(a.previousX+(a.x-a.previousX)*Interpolation)/100*area.width;
                float y = area.yMin + Simulation.Config.rules.lanes[a.lane]/60*area.height;
                bool holding = a.state == AgentState.Carrying;
                if (holding) AddRect(mesh,x-13,y-13,26,26,new Color(1,.85f,.35f));
                AddRect(mesh,x-10,y-10,20,20,a.state == AgentState.Celebrating ? Color.white : new Color(.2f,.7f,1));
                if (holding) AddRect(mesh,x+7,y-4,12,8,new Color(.75f,.35f,.12f));
            }
        }
        static void AddRect(UnityEngine.UI.VertexHelper mesh, float x, float y, float width, float height, Color color)
        {
            int start = mesh.currentVertCount;
            mesh.AddVert(new Vector3(x,y),color,Vector2.zero); mesh.AddVert(new Vector3(x,y+height),color,Vector2.zero);
            mesh.AddVert(new Vector3(x+width,y+height),color,Vector2.zero); mesh.AddVert(new Vector3(x+width,y),color,Vector2.zero);
            mesh.AddTriangle(start,start+1,start+2); mesh.AddTriangle(start,start+2,start+3);
        }
    }
}
