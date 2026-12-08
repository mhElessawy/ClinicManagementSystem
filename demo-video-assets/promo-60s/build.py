"""Build the clinic's 60-second Arabic customer presentation."""
import sys, json, asyncio, subprocess, shutil
from pathlib import Path
BASE = Path(__file__).resolve().parent
sys.path.insert(0, 'D:/project/Salon/demo-video-assets/promo-runtime')
sys.path.insert(0, 'D:/project/Salon/demo-video-assets/promo-60s')
import build as salon
from PIL import Image, ImageDraw, ImageOps

salon.BASE = BASE
salon.BG = '#0b2429'
salon.scenes = [
 (6,'عيادتك أكثر تنظيمًا','وقتك لرعاية مرضاك','نظام إدارة العيادات',['المواعيد','ملفات المرضى','التقارير'],'كل تفاصيل عيادتك في مكان واحد. من المواعيد، لمتابعة المرضى.'),
 (8,'مواعيد واضحة','واستقبال أكثر تنظيمًا','المواعيد والاستقبال',['تنظيم مواعيد المرضى','ربط الموعد بالطبيب','متابعة مواعيد اليوم'],'نظّم مواعيد المرضى حسب الطبيب والتاريخ، وتابع مواعيد اليوم، عشان فريق الاستقبال يشتغل بصورة أوضح.'),
 (8,'ملف لكل مريض','ومعلومات وقت الحاجة','بيانات المرضى',['بيانات المرضى والتواصل','سجل التشخيصات','الوصول لملف المريض'],'احتفظ ببيانات المرضى ووسائل التواصل، وارجع لسجل التشخيصات، عشان تتابع كل مريض بسهولة.'),
 (8,'تشخيصات منظمة','ومرفقات في مكانها','التشخيصات والمرفقات',['تسجيل التشخيص وتاريخه','ربط المريض والطبيب','إرفاق الصور وملفات PDF'],'سجّل التشخيص واربطه بالمريض والطبيب، وأرفق الصور وملفات بي دي إف، عشان تفاصيل المتابعة تبقى منظمة.'),
 (8,'فريق واحد','وأدوار واضحة','إدارة فريق العيادة',['الأطباء والتخصصات','المساعدون والاستقبال','حسابات حسب دور المستخدم'],'اجمع الأطباء والتخصصات والمساعدين والاستقبال في نظام واحد، مع حسابات وصلاحيات تناسب دور كل مستخدم.'),
 (8,'تقارير واضحة','لمتابعة العمل','التقارير والإحصائيات',['تقارير الأطباء والمرضى','تقارير التشخيصات','تصدير التقارير إلى Excel'],'راجع تقارير الأطباء والمرضى والتشخيصات، وصدّرها إلى إكسل، عشان تتابع بيانات عيادتك بصورة أوضح.'),
 (8,'بيانات عيادتك','داخل مساحة مستقلة','تنظيم العيادات والصلاحيات',['كود مستقل لكل عيادة','بيانات مرتبطة بالعيادة','دخول الفريق حسب الحساب'],'لكل عيادة كودها وبياناتها المستقلة، وفريقك يدخل بحساباته، مع تحديد الصلاحيات حسب الدور.'),
 (6,'رعاية أفضل تبدأ','بإدارة أكثر تنظيمًا','نظام إدارة العيادات',['نظّم المواعيد','تابع المرضى','راجع التقارير'],'نظام إدارة العيادات. اطلب عرضًا تجريبيًا، واكتشف المزايا بنفسك.')
]
PHOTO_MAP = [0,0,1,1,2,2,0,1]

def slide(i):
    dur,t1,t2,section,items,_ = salon.scenes[i]
    photo = Image.open(BASE/f'photo-{PHOTO_MAP[i]+1}.png').convert('RGB')
    im = ImageOps.fit(photo,(1920,1080),method=Image.Resampling.LANCZOS)
    overlay = Image.new('RGBA',im.size)
    od=ImageDraw.Draw(overlay)
    for x in range(1920):
        alpha=int(255*(.13+.84*min(1,max(0,(x-550)/600))))
        od.line((x,0,x,1080),fill=(7,28,34,alpha))
    im=Image.alpha_composite(im.convert('RGBA'),overlay).convert('RGB')
    d=ImageDraw.Draw(im)
    d.line((100,150,1820,150),fill='#72918d',width=2)
    salon.txt(d,'نظام إدارة العيادات',(1820,68),33,bold=True)
    salon.txt(d,'CLINIC MANAGEMENT',(100,77),24,salon.GOLD,False,'la')
    salon.txt(d,section,(1810,236),30,salon.GOLD)
    salon.txt(d,t1,(1810,322),66,bold=True)
    salon.txt(d,t2,(1810,420),59,bold=True)
    for k,label in enumerate(items):
        y=590+k*78
        d.ellipse((1787,y+10,1804,y+27),fill=salon.GOLD)
        salon.txt(d,label,(1750,y),34,salon.WHITE)
    if i in (0,7):
        d.rounded_rectangle((1100,860,1810,940),18,fill=salon.GOLD)
        salon.txt(d,'اطلب عرضًا تجريبيًا' if i==7 else 'كل تفاصيل عيادتك في مكان واحد',(1455,877),33,'#0b2429',True,'ma')
    salon.txt(d,'صور توضيحية مولّدة بالذكاء الاصطناعي',(100,1006),20,salon.WHITE,False,'la')
    salon.txt(d,f'{i+1:02d} / 08',(1810,1000),25,salon.GOLD)
    im.save(BASE/f'scene-{i+1:02d}.png')
    return im

def main():
    images=[slide(i) for i in range(8)]
    board=Image.new('RGB',(960,1080))
    for i,im in enumerate(images): board.paste(im.resize((480,270)),((i%2)*480,(i//2)*270))
    board.save(BASE/'storyboard.jpg')
    (BASE/'script-ar.txt').write_text('\n\n'.join(f'{sum(x[0] for x in salon.scenes[:i]):02d}–{sum(x[0] for x in salon.scenes[:i+1]):02d} ثانية\n{s[5]}' for i,s in enumerate(salon.scenes)),encoding='utf-8')
    print('Visuals ready',flush=True)
    asyncio.run(salon.voice())
    print('Arabic voice ready',flush=True)
    salon.audio()
    print('Soundtrack ready',flush=True)
    clips=[]
    for i,s in enumerate(salon.scenes):
        clip=BASE/f'clip-{i:02d}.mp4'
        vf=f"zoompan=z='min(zoom+0.00006,1.012)':x='iw/2-iw/zoom/2':y='ih/2-ih/zoom/2':d={s[0]*24}:s=1920x1080:fps=24,fade=t=in:st=0:d=0.22,fade=t=out:st={s[0]-.22}:d=0.22,format=yuv420p"
        salon.run(['-i',str(BASE/f'scene-{i+1:02d}.png'),'-vf',vf,'-t',str(s[0]),'-c:v','libx264','-preset','veryfast','-crf','20',str(clip)])
        clips.append(clip)
        print(f'Encoded {i+1}/8',flush=True)
    (BASE/'clips.txt').write_text('\n'.join("file '%s'"%p.name for p in clips))
    target=BASE/'Clinic-Promo-60s-AR.mp4'
    salon.run(['-f','concat','-safe','0','-i',str(BASE/'clips.txt'),'-i',str(BASE/'soundtrack.wav'),'-map','0:v:0','-map','1:a:0','-c:v','copy','-c:a','aac','-b:a','192k','-t','60','-movflags','+faststart',str(target)])
    verify=subprocess.run([salon.FF,'-hide_banner','-i',str(target),'-af','volumedetect','-f','null','-'],capture_output=True)
    (BASE/'verification.txt').write_text(verify.stderr.decode(errors='replace'),encoding='utf-8')
    verify.check_returncode()
    for t in (2,27,57):salon.run(['-ss',str(t),'-i',str(target),'-frames:v','1',str(BASE/f'check-{t}.jpg')])
    print('VERIFIED',target,target.stat().st_size,flush=True)

if __name__=='__main__':main()
