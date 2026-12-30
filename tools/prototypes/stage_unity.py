import subprocess,json,pathlib,sys
root=pathlib.Path('E:/UnityProject/GensokyoParty'); out=root/'output/stage-product-01';out.mkdir(exist_ok=True)
args=[__import__('os').environ['USERPROFILE'] + '/AppData/Local/Unity/bin/unity.exe','command']+sys.argv[1:]+['--caller','plugin','--skill','unity-pipeline','--project-path',str(root),'--format','json']
p=subprocess.run(args,cwd=root,capture_output=True,encoding='utf8',timeout=100)
(out/(sys.argv[1]+'.json')).write_text(p.stdout,encoding='utf8')
try:
 j=json.loads(p.stdout);print(json.dumps(j.get('data',{}).get('result',j.get('data')) if j.get('success') else j.get('errors'),ensure_ascii=False)[:9000])
except Exception:print(p.stdout[:1000],p.stderr[:1000])
sys.exit(p.returncode)
