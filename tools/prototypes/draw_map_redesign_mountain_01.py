# SPDX-License-Identifier: CC0-1.0
"""Authoring-only mountain kit diagram; no scene/game files are modified."""
from pathlib import Path
import matplotlib
matplotlib.use("Agg")
import matplotlib.pyplot as plt
from matplotlib import font_manager
from matplotlib.patches import Rectangle
ROOT=Path(__file__).resolve().parents[2]
OUT=ROOT/"planning/map-redesign-01"
font_manager.fontManager.addfont(str(ROOT/"docs/art/v06/fonts/SourceHanSansSC-Regular.otf"))
plt.rcParams.update({"font.family":"Source Han Sans SC","svg.fonttype":"path"})
fig=plt.figure(figsize=(19.2,10.8),dpi=100,facecolor="#fafbf7")
fig.text(.05,.94,"B1 · 妖怪之山：模块拆分与组装",fontsize=25,color="#273f35")
fig.text(.05,.90,"设计示意 / 2m 隐藏单位格 / 4m 高度层 / 不代表已完成三维资源",fontsize=12,color="#64756a")
ax=fig.add_axes([.035,.21,.61,.65],projection="3d",computed_zorder=False)
ax.set_facecolor("#fafbf7")
def box(x,z,y,w,d,h,color):
 ax.bar3d(x,z,y,w,d,h,color=color,edgecolor="#5e7268",linewidth=.5,shade=True)
for z,d in [(0,8),(8,8),(16,4)]:
 for x in [0,8,16]:box(x,z,0,8,d,4,"#a5b8a0" if d==8 else "#8fa58e")
for x in [0,8,16]:box(x,4,4,8,8,4,"#8fa397")
box(8,12,4,8,8,4,"#8fa397")
for x in [4,12]:box(x,4,8,8,8,4,"#7f998f")
box(8,12,8,8,8,4,"#7f998f")
box(8,12,12,8,8,8,"#718d84")
box(6,4,12,12,8,.5,"#a8c69c")
# Shrine proxy, not a delivered model.
box(8,5,12.5,8,6,3,"#d9e5de")
box(7.5,4.5,15.5,9,7,1,"#537b79")
# Waterfall section diagram on the right face, +Z is depth here.
for y in [0,4,8]:box(23.8,8,y,.3,4,4,"#75bed9")
box(16,8,11.6,8,4,.4,"#91afa0")
box(24,8,-.8,8,4,.2,"#95cde3")
ax.text(12,7,18,"守矢台地 Y12",fontsize=11,color="#334e3c",zorder=20)
ax.text(12,17,21,"山顶 Y20",fontsize=11,color="#334e3c",zorder=20)
ax.text(26,10,7,"瀑布\n3×4m",fontsize=11,color="#315b76",zorder=20)
ax.set(xlim=(-2,34),ylim=(-2,24),zlim=(-1,23),xlabel="X / m",ylabel="Z / m",zlabel="Y / m")
ax.view_init(elev=26,azim=-67)
ax.set_box_aspect((36,26,24))
ax.grid(False)
for axis in [ax.xaxis,ax.yaxis,ax.zaxis]:
 axis.pane.set_facecolor((.97,.98,.96,0));axis.pane.set_edgecolor((.8,.85,.8,0));axis.set_tick_params(labelsize=8)
x=.68
fig.text(x,.81,"一套山体，分层批量拼装",fontsize=19,color="#334e3c")
lines=[
"MT-01 完整山脚   4×4格 / 高4m",
"MT-02 半深山脚   4×2格 / 高4m",
"MT-03 叠层山体   4×4格 / 高4m",
"MT-04 山顶       4×4格 / 高8m",
"MT-05 直崖壁     4×1格 / 高4m",
"MT-06 转角崖壁   2×2格 / 高4m",
"MT-07 山脊/台阶  4×2格 / 高4m",
"MT-08 守矢台地   6×4格 / 顶Y12",
"MT-09 瀑布段     2×1格 / 高4m",
"MT-10 水盆       4×2格 / 独立占地",
"",
"底层：6完整件 + 3半深件 = 24×20m",
"叠层：7个承托件，4m一层向后退",
"上层：台地与峰顶分开，不用单一圆锥",
"神社：12×8m，台地承托，屋顶至Y19",
"崖壁：表面替换/包边，不扩山体总框",
"",
"右侧瀑布/水盆为连接示意；",
"水盆需另留占地，不能侵入主路。",
"本图着色用于区分模块，非最终材质。"]
fig.text(x,.76,"\n".join(lines),fontsize=11,color="#536c5b",va="top",linespacing=1.6)
fig.text(.06,.13,"道路 Y0  ────────────────────────────  山前保持等高，角色不沿坡面斜走",fontsize=13,color="#46634f")
fig.text(.06,.085,"占地总框 12×10格；山体最高20m。图中为体量装配示意，终模仍需共边、连接口及镜头遮挡复核。",fontsize=11,color="#64756a")
fig.savefig(OUT/"B1-mountain.png",dpi=100)
fig.savefig(OUT/"B1-mountain.svg",dpi=100)
plt.close(fig)
print("B1 mountain diagram 1920x1080")

