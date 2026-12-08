import sys, subprocess, json
from pathlib import Path
BASE=Path(__file__).resolve().parent
sys.path.insert(0,'D:/project/Salon/demo-video-assets/promo-60s')
import build as b
from PIL import Image,ImageDraw,ImageOps
shots=[
 ('dashboard',6,'كل تفاصيل عيادتك في مكان واحد','لوحة التحكم'),
 ('appointments',5,'تنظيم المواعيد حسب الطبيب والتاريخ','المواعيد والاستقبال'),
 ('appointment-create',3,'تسجيل الموعد وسبب الزيارة','المواعيد والاستقبال'),
 ('patients',4,'بيانات المرضى ووسائل التواصل','ملفات المرضى'),
 ('patient-details',4,'بيانات المريض والطبيب المعالج','ملفات المرضى'),
 ('diagnoses',3,'تشخيصات مرتبطة بالمريض والطبيب','التشخيصات والمرفقات'),
 ('diagnosis-details',2,'مراجعة تفاصيل التشخيص','التشخيصات والمرفقات'),
 ('diagnosis-create',3,'تسجيل التشخيص وإرفاق الملفات','التشخيصات والمرفقات'),
 ('doctors',3,'الأطباء والتخصصات في مكان واحد','إدارة فريق العيادة'),
 ('assistants',3,'تنظيم حسابات المساعدين','إدارة فريق العيادة'),
 ('receptionists',2,'إدارة فريق الاستقبال وحساباته','إدارة فريق العيادة'),
 ('reports',3,'تقارير لمتابعة بيانات العمل','التقارير والإحصائيات'),
 ('patients-report',3,'تقارير المرضى وتصدير Excel','التقارير والإحصائيات'),
 ('diagnoses-report',2,'تقارير التشخيصات مع فلاتر البحث','التقارير والإحصائيات'),
 ('clinics',3,'كود مستقل وبيانات لكل عيادة','العيادات والصلاحيات'),
 ('login',5,'دخول الفريق حسب العيادة ونوع الحساب','العيادات والصلاحيات'),
 ('manager-dashboard',6,'اطلب عرضًا تجريبيًا واكتشف المزايا بنفسك','نظام إدارة العيادات'),
]

def compose(i,shot):
 name,dur,benefit,section=shot
 im=Image.new('RGB',(1920,1080),'#10232b');d=ImageDraw.Draw(im)
 b.txt(d,section,(1845,22),37,b.WHITE,True)
 b.txt(d,'نظام إدارة العيادات',(75,34),27,b.GOLD,False,'la')
 d.rounded_rectangle((60,100,1860,1000),18,fill=b.GOLD)
 screen=Image.open(BASE/(name+'.jpg')).convert('RGB')
 if name=='diagnosis-create':
  # Show the diagnosis and attachment controls at readable size within the long real form.
  screen=screen.crop((0,screen.height-720,screen.width,screen.height))
 screen=ImageOps.contain(screen,(1788,888),Image.Resampling.LANCZOS)
 d.rectangle((66,106,1854,994),fill='#f8f9fa')
 im.paste(screen,(66+(1788-screen.width)//2,106+(888-screen.height)//2))
 b.txt(d,benefit,(1845,1016),31,b.WHITE,True)
 b.txt(d,'شاشات فعلية • بيانات تجريبية',(75,1028),21,b.MUTED,False,'la')
 path=BASE/f'frame-{i:02d}.png';im.save(path)
 return path,im

def main():
 assert sum(s[1] for s in shots)==60
 frames=[compose(i,s) for i,s in enumerate(shots)]
 board=Image.new('RGB',(960,270*5),'#10232b')
 for j,i in enumerate([0,1,3,4,5,7,8,11,14,16]): board.paste(frames[i][1].resize((480,270)),((j%2)*480,(j//2)*270))
 board.save(BASE/'screens-overview.jpg')
 clips=[]
 for i,shot in enumerate(shots):
  dur=shot[1];clip=BASE/f'clip-{i:02d}.mp4'
  if '--reuse' in sys.argv and i!=7 and clip.exists():
   clips.append(clip);continue
  vf=f"zoompan=z='min(zoom+0.00004,1.006)':x='iw/2-iw/zoom/2':y='ih/2-ih/zoom/2':d={dur*24}:s=1920x1080:fps=24,fade=t=in:st=0:d=0.14,fade=t=out:st={dur-.14}:d=0.14,format=yuv420p"
  b.run(['-i',str(frames[i][0]),'-vf',vf,'-t',str(dur),'-c:v','libx264','-preset','veryfast','-crf','19',str(clip)])
  clips.append(clip); print(f'Encoded {i+1}/{len(shots)}',flush=True)
 (BASE/'clips.txt').write_text('\n'.join("file '%s'"%p.name for p in clips))
 target=BASE/'Clinic-Real-Pages-60s-AR.mp4'
 b.run(['-f','concat','-safe','0','-i',str(BASE/'clips.txt'),'-i',str(BASE.parent/'promo-60s/soundtrack.wav'),'-map','0:v:0','-map','1:a:0','-c:v','copy','-c:a','aac','-b:a','192k','-t','60','-movflags','+faststart',str(target)])
 result=subprocess.run([b.FF,'-hide_banner','-i',str(target),'-af','volumedetect','-f','null','-'],capture_output=True)
 (BASE/'verification.txt').write_text(result.stderr.decode(errors='replace'),encoding='utf-8');result.check_returncode()
 for t in (2,15,27,40,57):b.run(['-ss',str(t),'-i',str(target),'-frames:v','1',str(BASE/f'check-{t}.jpg')])
 (BASE/'shot-list.json').write_text(json.dumps(shots,ensure_ascii=False,indent=2),encoding='utf-8')
 print('VERIFIED',target,target.stat().st_size,flush=True)

if __name__=='__main__':main()
