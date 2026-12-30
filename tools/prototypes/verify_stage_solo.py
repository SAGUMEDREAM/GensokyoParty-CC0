# SPDX-License-Identifier: CC0-1.0
import json,pathlib,sys,time,urllib.request,subprocess
folder=pathlib.Path(sys.argv[1]).resolve()
def until(read,label,timeout=12):
    end=time.monotonic()+timeout
    while time.monotonic()<end:
        value=read()
        if value:return value
        time.sleep(.05)
    raise RuntimeError('Timed out: '+label)
def command(value):
    f=folder/'control.txt';until(lambda:not f.exists(),'control ready');temp=folder/'control.pending';temp.write_text(value,encoding='utf8');temp.replace(f);until(lambda:not f.exists(),value)
def state():
    try:return json.loads((folder/'status.json').read_text(encoding='utf8'))
    except PermissionError:return None
def public():
    with urllib.request.urlopen('http://127.0.0.1:8181/api/portrait/public',timeout=8) as response:return json.load(response)
def capture(name):
    command('capture:'+name);until(lambda:(folder/(name+'.png')).exists(),name)
fast='--fast' in sys.argv
report={'kind':'Real Unity Windows Player, '+('fast internal QA tempo' if fast else 'normal animation speed')+', UI button callbacks; automated decisions are explicitly internal QA','passed':False}
try:
    resume='--resume-final' in sys.argv
    samples=[];begin=time.monotonic();next_capture=begin;count=0
    if not resume:
        command('restart')
        if not fast:command('tempo:normal')
        command('ui:开始十二轮试玩')
        until(lambda:(state() or {}).get('started'),'normal solo UI starts');time.sleep(.8)
        command('ui:符卡  3');capture('solo-hand');command('ui:掷骰  D6');capture('solo-roll')
        while time.monotonic()-begin<600:
            s=public()
            if s['state']['finished']:break
            if fast and s['state']['decisionSeat']!=0 and not s['state']['busy'] and not (folder/'delivery-ai.png').exists():capture('delivery-ai')
            if '--record' in sys.argv and time.monotonic()-begin<16 and time.monotonic()>=next_capture:
                (folder/'video').mkdir(exist_ok=True)
                name='video/frame'+str(len(samples)).zfill(4)
                stamp=time.monotonic();capture(name);samples.append((name+'.png',stamp));next_capture=stamp+.3
            if not s['state']['busy'] and s['state']['decisionSeat']==0:command('auto-human');count+=1
            else:time.sleep(.08)
    # The HTTP projection can finish one Update before the 150ms status-file flush.
    # Wait for the native file to reach the same completion, not merely for valid JSON.
    final=until(lambda:s if (s:=state()) and s['finished'] and not s['busy'] else None,'final native ledger and arrival animation')
    assert final['turn']==48,final
    report.update(final=final,resumedFinal=resume)
    if not resume:report.update(humanDecisions=count,automatedSeconds=time.monotonic()-begin)
    elif '--record' in sys.argv:
        samples=[('video/'+p.name,p.stat().st_mtime) for p in sorted((folder/'video').glob('frame*.png'))]
    capture('solo-result');command('ui:再来一局');until(lambda:(state() or {}).get('started') and (state() or {}).get('turn')==0,'same solo mode rematch');capture('solo-rematch')
    command('host:pause');command('overview');time.sleep(1);capture('art-overview')
    for region in ['shrine','village','forest','manor','mountain','bamboo']:
        command('inspect:'+region);time.sleep(.8);capture('art-'+region)
    if samples:
        manifest=folder/'video-frames.txt'
        manifest.write_text(''.join("file '"+name+"'\nduration "+str((samples[i+1][1]-stamp) if i+1<len(samples) else .3)+'\n' for i,(name,stamp) in enumerate(samples)),encoding='utf8')
        result=subprocess.run(['E:/Program Files/ffmpeg/bin/ffmpeg.exe','-y','-hide_banner','-loglevel','warning','-f','concat','-safe','0','-i',str(manifest),'-vf','scale=1280:-2','-r','15','-c:v','libx264','-preset','veryfast','-crf','22','-pix_fmt','yuv420p',str(folder/'normal-gameplay.mp4')],capture_output=True,text=True)
        (folder/'recording.txt').write_text(result.stderr,encoding='utf8');assert result.returncode==0
        report['recording']={'source':'Unity ScreenCapture only; actual timestamps; native capture approximately 3 fps, encoded at 15 fps','nativeFrames':len(samples),'seconds':samples[-1][1]-samples[0][1]+.3}
    report['passed']=True
    print('PASS '+('fast internal QA' if fast else 'normal-speed')+' native solo: UI start, private hand, real roll button, 12 rounds, UI rematch, seven art views; recording when requested')
except Exception as error:
    report['error']=repr(error);raise
finally:(folder/'solo-verification.json').write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf8')
