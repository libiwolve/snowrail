"""Build a small, explicitly offline listening pack; does not record the Unity mixer."""
from pathlib import Path
import sys,wave,subprocess,json,shutil,html
import numpy as np

root=Path(__file__).resolve().parents[1]
source=root/'Project/snowrail/Assets/Audio/SandboxDemo'
out=Path(sys.argv[1]);out.mkdir(parents=True,exist_ok=True)
(out/'audio').mkdir(exist_ok=True)
sr=48000
def read(name):
    with wave.open(str(source/(name+'.wav')),'rb') as f:return np.frombuffer(f.readframes(f.getnframes()),'<i2').astype(float)/32768
def save(name,a):
    if np.max(np.abs(a))>.9:a*=.9/np.max(np.abs(a))
    with wave.open(str(out/'audio'/(name+'.wav')),'wb') as f:
        f.setframerate(sr);f.setnchannels(1);f.setsampwidth(2);f.writeframes((a*32767).astype('<i2').tobytes())
def add(track,name,at,gain=1):
    x=read(name)*gain;i=int(at*sr);track[i:i+len(x)]+=x[:len(track)-i]

cards=np.zeros(sr*24)
sequence=[(1,'CardPick1','拿牌'),(3,'CardTurn1','翻牌'),(5,'CardPlace1','摆入槽位'),(7,'CardReject','不合法退回'),(9,'CardPick2','再次拿牌'),(11,'CardPlace2','重新摆放'),(13,'CardAccept','确认被接受'),(16,'SupplyCloth','物资实际到账：布包'),(19,'SupplyMetal','工具实际到账：金属'),(22,'CardTurn2','收牌')]
for at,name,_ in sequence:add(cards,name,at)
save('cards',cards)

seconds=60;n=seconds*sr;t=np.arange(n)/sr
music_path=root/'Project/snowrail/Assets/Audio/Øneheart - Snowfall.mp3'
raw=subprocess.check_output(['ffmpeg','-v','error','-i',str(music_path),'-t',str(seconds),'-f','f32le','-ac','1','-ar',str(sr),'-'])
music=np.frombuffer(raw,'<f4');music=np.pad(music,(0,max(0,n-len(music))))[:n]
def loop(name):return np.resize(read(name),n)
speed=np.interp(t,[0,3,7,27,30,36,40,53,58,60],[0,0,1,1,0,0,1,1,0,0])
danger=np.interp(t,[0,11,14,18,21,60],[0,0,1,1,0,0])
lake=np.interp(t,[0,25,30,36,40,60],[0,0,1,1,0,0])
fade=np.minimum(1,t/3)*np.minimum(1,(60-t)/3)
mix=(music*.13*(1-.65*danger)+loop('SnowWindLoop')*.38*.45*(1-.25*lake)+loop('RailLoop')*.42*np.sqrt(speed)+loop('LakeAirLoop')*.30*lake*(1-.7*speed))*fade
save('journey-layout',mix)
geiger=np.zeros(sr*8);r=np.random.default_rng(1120);at=.4
while at<7:
    add(geiger,'GeigerClick'+str(int(r.integers(1,4))),at,.8)
    at+=r.uniform(.10,.85)*(1-.65*min(at/6,1))
save('geiger-example',geiger)
for path in source.glob('*.wav'):shutil.copy2(path,out/'audio'/path.name)
timeline=' · '.join(f'{at:02d}s {text}' for at,_,text in sequence)
page='''<!doctype html><meta charset="utf-8"><title>余烬 · 明早验收</title><style>
body{background:#19242e;color:#deded5;font:17px/1.7 system-ui,"Microsoft YaHei";max-width:1000px;margin:50px auto;padding:0 25px}h1{font-size:36px;color:#d6bb88}h2{font-size:23px;color:#d6bb88}section{padding:24px 28px;background:#22313b;border:1px solid #41515b;border-radius:12px;margin:22px 0}audio{width:100%;margin:12px 0}small{color:#b5c5cf}a{color:#d6bb88}img{width:100%;border-radius:8px}table{border-collapse:collapse;width:100%}td,th{text-align:left;padding:9px;border-bottom:1px solid #40515b}.tag{color:#b4c9ce;font-size:14px}li{margin:8px 0}</style>
<div class="tag">SNOWRAIL · 11月20日晚 · 地图侧交接候选</div><h1>两站之间，给一分钟起伏</h1>
<p>先听声音，再进原 Unity 工程试玩。以下音频是<strong>离线试听编排，不是游戏录音</strong>。卡牌、盖格声音只交素材，没有接管事件或车内仪表。</p>
<section><h2>01 · 一分钟旅程音量编排</h2><audio controls src="audio/journey-layout.wav"></audio><p>0–11 秒离站 → 11–21 秒核坑段音乐退后 → 27–36 秒湖岸停车缓和 → 40 秒再次出发 → 58 秒停靠。</p><small>音乐沿用 Intro 的 Snowfall。真实游戏按车速、天气、已知湖岸与辐射等级混音，不会按这条时间线强制推进。</small></section>
<section><h2>02 · 厚纸卡牌手感</h2><audio controls src="audio/cards.wav"></audio><p>'''+timeline+'''</p><small>合成试音第一版。摆到槽位与确认成功分开；到账声音由实际结算触发，明早可挑出不合适的声音替换。</small></section>
<section><h2>03 · 盖格素材的疏密示例</h2><audio controls src="audio/geiger-example.wav"></audio><small>仅供 Evan 试听；这不是现实剂量模型，也没有在地图中新增隐形仪器或扣血。</small></section>
<section><h2>地图与模型</h2><img src="models.jpg" alt="六个可复用的低多边形模型"><p>备物棚、取水台、雪橇；信号绞盘、检修柜；湖岸挡风架。纯模型，不含奖励、交互、自动探险布局。</p><p>原工程菜单：Snowrail → 沙盘 → 两站演示 → 打开可行车演示（正式SandboxMap），随后 Play。无需再次生成地区。</p></section>
<section><h2>明早优先检查</h2><ol><li>先只听风雪和音乐，会不会互相抢？停车时是否能听出缓和？</li><li>核坑能否一眼辨认，湖岸能否让人自然想停？</li><li>拉远纸图是否记住已发现的捕鱼点；拉近能否看清挡风架？</li><li>看桌面：时钟与温度计是否跟随调试状态，天气球与灯火是否自然？</li></ol><p>详细现况、地点和待接事项见同目录《交接说明.md》。本批未修改探险、事件、UI 或列车内部代码。</p></section>
<details><summary>单独试听与替换</summary>'''
for name in ['CardPick1','CardTurn1','CardPlace1','CardAccept','CardReject','SupplyCloth','SupplyMetal','SnowWindLoop','RailLoop','LakeAirLoop']:
    page+=f'<p>{html.escape(name)}</p><audio controls preload="none" src="audio/{name}.wav"></audio>'
page+='</details>'
(out/'先听再玩.html').write_text(page,encoding='utf-8')
(out/'试听时间点.json').write_text(json.dumps(sequence,ensure_ascii=False,indent=2),encoding='utf-8')
print(out)
