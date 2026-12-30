// SPDX-License-Identifier: CC0-1.0
using GP.Session;
using UnityEngine;

namespace GP.Play01
{
    public sealed partial class QuickWorld
    {
        private readonly LineRenderer[] routeGuide = new LineRenderer[2];
        private readonly LineRenderer[] routeArrow = new LineRenderer[2];
        private readonly BoardBadge[] routeBadges = new BoardBadge[2];
        private readonly int[] routeEnds = {-1,-1};

        public void PreviewBranch(string choice)
        {
            for(int i=0;i<2;i++){
                if(routeEnds[i]<0||routeArrow[i]==null)continue;
                bool picked=choice==(i==0?"main":"short");
                bool muted=!picked&&!string.IsNullOrEmpty(choice);
                float stroke=picked?.55f:muted?.14f:i==0?.26f:.32f;
                routeGuide[i].widthMultiplier=stroke;
                routeArrow[i].widthMultiplier=stroke;
                routeBadges[i].accent.sharedMaterial=Ink(picked?"BC3027":muted?"58505F":i==0?"A84B26":"156869");
            }
        }

        // Follow the same main-ring prediction as the route buttons until the next decision.
        public void ShowRoutes(int originNode, int steps)
        {
            for (int branch = 0; branch < routeGuide.Length; branch++)
            {
                var line = routeGuide[branch];
                if (originNode < 0)
                {
                    if (line != null) line.enabled = false;
                    routeEnds[branch]=-1;
                    if(routeArrow[branch]!=null)routeArrow[branch].enabled=false;
                    if(routeBadges[branch]!=null)routeBadges[branch].root.gameObject.SetActive(false);
                    continue;
                }
                if (line == null)
                {
                    line = Root(branch == 0 ? "Main road preview" : "Shortcut preview").AddComponent<LineRenderer>();
                    routeGuide[branch] = line;
                    line.sharedMaterial = Ink(branch == 0 ? "D19639" : "288F95");
                    line.useWorldSpace = true;
                    line.widthMultiplier = branch == 0 ? .23f : .32f;
                    line.numCornerVertices = 3;
                    line.numCapVertices = 3;
                    line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
                line.enabled = true;
                line.positionCount = steps + 1;
                int node = originNode;
                for (int k = 0; k <= steps; k++)
                {
                    line.SetPosition(k, nodes[node]+new Vector3(branch == 0 ? -.24f : .24f,.39f,0));
                    if(k==steps){routeEnds[branch]=node;break;}
                    var point = MapNodes[node];
                    node = branch == 1 && k == 0 ? point.Shortcut : point.Next;
                }
                if(stageBoard){
                    if(routeBadges[branch]==null){
                        routeBadges[branch]=MakeBoardBadge(branch==0?"Main destination":"Shortcut destination",PortraitPresentation?104:158,PortraitPresentation?25:28,false);
                        routeBadges[branch].accent.sharedMaterial=Ink(branch==0?"A84B26":"156869");
                        routeBadges[branch].caption.color=Tint("FFF6DB");
                        var arrow=routeArrow[branch]=Root(branch==0?"Main direction":"Shortcut direction").AddComponent<LineRenderer>();
                        arrow.sharedMaterial=line.sharedMaterial;arrow.useWorldSpace=true;arrow.positionCount=3;
                        arrow.widthMultiplier=.28f;arrow.numCapVertices=3;arrow.numCornerVertices=3;
                        arrow.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                    }
                    routeBadges[branch].root.gameObject.SetActive(true);
                    routeBadges[branch].caption.text=(PortraitPresentation?"":branch==0?"主路 · ":"支路 · ")+MapNodes[node].Name;
                    routeArrow[branch].enabled=true;
                    var end=line.GetPosition(steps);var direction=(end-line.GetPosition(steps-1)).normalized;
                    var side=Vector3.Cross(Vector3.up,direction);
                    routeArrow[branch].SetPositions(new[]{end-direction*.9f-side*.55f,end,end-direction*.9f+side*.55f});
                }
            }
        }
        private void PositionRouteMarks(System.Collections.Generic.List<Rect> occupied)
        {
            if(routeEnds[0]<0&&routeEnds[1]<0)return;
            for(int branch=0;branch<2;branch++){
                if(routeEnds[branch]<0||routeBadges[branch]==null)continue;
                var origin=cam.WorldToScreenPoint(nodes[routeEnds[branch]]);
                var viewport=cam.pixelRect;
                Rect selected=default;
                float best=float.PositiveInfinity;
                // Prefer the space above the destination. Occupied tiles often need a side label.
                for(int row=-2;row<=2;row++)for(int col=-1;col<=1;col++){
                    if(row==0&&col==0)continue;
                    float x=Mathf.Clamp(origin.x+col*68,viewport.xMin+46,viewport.xMax-46);
                    float y=Mathf.Clamp(origin.y+row*34,viewport.yMin+18,viewport.yMax-18);
                    var area=new Rect(x-44,y-16,88,32);
                    float cost=(area.center-(Vector2)origin).sqrMagnitude+(row<0?1600:0);
                    if(area.Contains(origin))cost+=20000;
                    foreach(var other in occupied)if(other.Overlaps(area))cost+=30000;
                    if(cost<best){best=cost;selected=area;}
                }
                occupied.Add(selected);
                FaceBadge(routeBadges[branch],cam.ScreenToWorldPoint(new Vector3(selected.center.x,selected.center.y,2)));
            }
        }
    }
}
