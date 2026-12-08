"""90-second Arabic promotion using verified captures of the real application."""
import sys, json, math, wave, re, subprocess, asyncio
from pathlib import Path
BASE=Path(__file__).resolve().parent
SOURCES=BASE.parent/'site-promo'
sys.path.insert(0,'D:/project/Salon/demo-video-assets/promo-runtime')
import edge_tts, imageio_ffmpeg, arabic_reshaper, numpy as np
from bidi.algorithm import get_display
from PIL import Image, ImageDraw, ImageFont, ImageOps, ImageFilter
FF=imageio_ffmpeg.get_ffmpeg_exe()
W,H,FPS=1920,1080,24
WHITE='#f6fbff';MUTED='#a8bfc6';MINT='#5be0bd';GOLD='#edc47e';BG='#091b26'
FONT='C:/Windows/Fonts/segoeui.ttf';BOLD='C:/Windows/Fonts/segoeuib.ttf'
chapters=[
 (6,'عيادتك في مكان واحد','مواعيد ومرضى وملفات؟ خلّي إدارة عيادتك في مكان واحد.'),
 (8,'رؤية أوضح ليومك','ابدأ يومك بلوحة تحكم واضحة. تابع فريق العيادة، والمرضى والتشخيصات، ومواعيد اليوم.'),
 (10,'من أول حجز','من أول مكالمة للاستقبال، سجّل الموعد وحدد الطبيب والمريض وسبب الزيارة. وتابع الحجوزات وحالة كل موعد بصورة منظمة.'),
 (10,'كل مريض له ملف','بيانات مرضاك تبقى قدامك وقت الحاجة. ابحث بالاسم أو الرقم المدني أو التليفون، وافتح بيانات المريض والطبيب المعالج بسهولة.'),
 (10,'متابعة منظمة','سجّل التشخيص بتاريخه، واربطه بالمريض والطبيب. وأرفق الصور وملفات بي دي إف، عشان المتابعة تبقى أوضح.'),
 (8,'قوالب جاهزة لفريقك','جهّز قوالب تشخيص لعيادتك أو لتخصص معين، واستخدمها أثناء التسجيل، مع ملاحظاتك الخاصة.'),
 (8,'فريقك يعمل معًا','نظّم بيانات الأطباء وتخصصاتهم، والمساعدين والاستقبال، مع حسابات دخول تناسب دور كل فرد.'),
 (8,'الفاتورة بكل تفاصيلها','راجع فواتير المرضى والخدمات، والمدفوع والمتبقي، وحالة السداد. وافتح الفاتورة للطباعة بسهولة.'),
 (8,'أرقام تساعدك تتابع','راجع تقارير الأطباء والمرضى والتشخيصات، وحدد الفترة والطبيب. وصدّر التقارير لإكسل بسهولة.'),
 (8,'عيادتك وحسابات فريقك','لكل عيادة كودها وبياناتها المستقلة. وفريقك يدخل بحساباته حسب نوع المستخدم.'),
 (6,'ابدأ بعرض تجريبي','وقتك لرعاية مرضاك. احجز عرضًا تجريبيًا، واكتشف المزايا بنفسك.')
]
# Chapter, screenshot, seconds, principal benefit, supporting copy, layout.
shots=[
 (0,'dashboard',3,'عيادتك مشغولة؟','مواعيد • مرضى • ملفات • حسابات','intro'),
 (0,'manager-dashboard',3,'كل التفاصيل... في مكان واحد','نظام إدارة العيادات','reveal'),
 (1,'manager-dashboard',4,'اعرف الصورة كاملة','الأطباء والمساعدون والاستقبال','screen'),
 (1,'dashboard',4,'ابدأ يومك برؤية أوضح','بيانات ومواعيد اليوم أمامك','screen'),
 (2,'appointments',4,'موعد واضح. يوم أكثر تنظيمًا.','الحالة والتاريخ والمريض','screen'),
 (2,'appointment-create',3,'سجّل تفاصيل الحجز','المريض والطبيب وسبب الزيارة','screen'),
 (2,'calendar',3,'شاهد حجوزاتك حسب اليوم','عرض آخر للمواعيد المجدولة','screen'),
 (3,'patients',5,'ابحث... ووصل لبيانات المريض','بالاسم أو الرقم المدني أو الهاتف','screen'),
 (3,'patient-details',5,'بيانات المريض وقت الحاجة','التواصل والعنوان والطبيب المعالج','screen'),
 (4,'diagnoses',3,'التشخيصات في سجل منظم','المريض والطبيب والتاريخ','screen'),
 (4,'diagnosis-details',3,'ارجع لتفاصيل المتابعة','ملاحظات التشخيص في مكانها','screen'),
 (4,'diagnosis-create',4,'الملاحظات والمرفقات معًا','صور وملفات PDF داخل التشخيص','screen'),
 (5,'templates',4,'جهّز النصوص المتكررة','قوالب للعيادة أو لتخصص معين','screen'),
 (5,'diagnosis-create',4,'استخدم القالب أثناء التشخيص','خيارات جاهزة مع مساحة للملاحظات','picker'),
 (6,'doctors',3,'فريق واحد. أدوار واضحة.','الأطباء والتخصصات','screen'),
 (6,'assistants',2.5,'نظّم فريق المساعدة','بيانات وحسابات المساعدين','screen'),
 (6,'receptionists',2.5,'الاستقبال جزء من المنظومة','حسابات فريق الاستقبال','screen'),
 (7,'invoices',4,'تابع المدفوع والمتبقي','الفواتير وحالة السداد','screen'),
 (7,'invoice-details',4,'كل فاتورة بكل تفاصيلها','الخدمات والمبالغ وخيار الطباعة','screen'),
 (8,'reports',3,'من البيانات... لرؤية أوضح','مركز التقارير والإحصائيات','screen'),
 (8,'patients-report',2.5,'تقارير يمكنك تصديرها','قوائم المرضى وتصدير Excel','screen'),
 (8,'diagnoses-report',2.5,'تابع حسب الفترة والطبيب','فلاتر وتقارير التشخيصات','screen'),
 (9,'clinics',3,'كود مستقل لكل عيادة','تنظيم العيادات والاشتراكات','screen'),
 (9,'login',5,'لكل فرد حسابه ودوره','كود العيادة ونوع المستخدم','screen'),
 (10,'manager-dashboard',6,'وقتك لرعاية مرضاك.','وخلي الإدارة في مكان واحد.','outro')
]

def txt(d,s,xy,size=40,color=WHITE,bold=False,anchor='ra'):
 d.text(xy,get_display(arabic_reshaper.reshape(s)),font=ImageFont.truetype(BOLD if bold else FONT,size),fill=color,anchor=anchor)

def run(args):
 p=subprocess.run([FF,'-hide_banner','-loglevel','error','-y']+args,capture_output=True)
 if p.returncode:raise RuntimeError(p.stderr.decode(errors='replace'))

def seconds(path):
 p=subprocess.run([FF,'-i',str(path)],capture_output=True)
 m=re.search(rb'Duration: (\d+):(\d+):([\d.]+)',p.stderr)
 return int(m[1])*3600+int(m[2])*60+float(m[3])

async def voices():
 sem=asyncio.Semaphore(3)
 async def one(i,c):
  async with sem:
   dest=BASE/f'voice-v2-{i:02d}.mp3'
   if not dest.exists():await edge_tts.Communicate(c[2],'ar-EG-ShakirNeural',rate='+8%').save(str(dest))
 await asyncio.gather(*(one(i,c) for i,c in enumerate(chapters)))

def audio():
 timings=[]
 for i,(dur,title,voice) in enumerate(chapters):
  length=seconds(BASE/f'voice-v2-{i:02d}.mp3');speed=max(1,length/(dur-.5))
  if speed>1.26:raise ValueError(f'Chapter {i} needs shorter narration ({length:.2f}s in {dur}s)')
  run(['-i',str(BASE/f'voice-v2-{i:02d}.mp3'),'-af',f'atempo={speed:.6f},adelay=180:all=1,apad','-t',str(dur),'-ar','48000','-ac','1',str(BASE/f'part-{i:02d}.wav')])
  timings.append({'chapter':title,'voice_seconds':round(length,3),'slot_seconds':dur,'tempo':round(speed,3)})
 (BASE/'audio-list.txt').write_text('\n'.join("file 'part-%02d.wav'"%i for i in range(len(chapters))))
 run(['-f','concat','-safe','0','-i',str(BASE/'audio-list.txt'),'-c:a','pcm_s16le',str(BASE/'voice.wav')])
 # An original light instrumental with warm pads, a soft pulse and short transition chimes.
 sr=48000;t=np.arange(90*sr,dtype=np.float32)/sr;music=np.zeros_like(t)
 chords=[(130.81,164.81,196),(110,130.81,164.81),(87.31,110,130.81),(98,123.47,146.83)]
 for bar in range(30):
  start=bar*3;mask=(t>=start)&(t<start+3);u=t[mask]-start
  envelope=np.minimum(1,u/.55)*np.minimum(1,(3-u)/.65)
  chord=chords[bar%4]
  pad=sum(np.sin(2*np.pi*f*t[mask]) for f in chord)/3
  music[mask]+=pad*envelope*.045
  for k in range(5):
   st=start+k*.6;sel=(t>=st)&(t<min(90,st+.5));v=t[sel]-st
   f=chord[k%3]*4
   music[sel]+=.034*np.sin(2*np.pi*f*v)*np.exp(-v*8)*np.minimum(1,v/.015)
 for st in np.arange(0,90,.6):
  sel=(t>=st)&(t<st+.15);v=t[sel]-st
  music[sel]+=.018*np.sin(2*np.pi*78*v)*np.exp(-v*32)*np.minimum(1,v/.008)
 for st in np.cumsum([0]+[c[0] for c in chapters])[:-1]:
  sel=(t>=st)&(t<st+.65);v=t[sel]-st
  music[sel]+=.022*(np.sin(2*np.pi*784*v)+.5*np.sin(2*np.pi*1175*v))*np.exp(-v*9)*np.minimum(1,v/.018)
 music*=np.minimum(1,t/1.2)*np.minimum(1,(90-t)/2)
 with wave.open(str(BASE/'music-original.wav'),'wb') as w:
  w.setnchannels(1);w.setsampwidth(2);w.setframerate(sr);w.writeframes((np.clip(music,-1,1)*32767).astype('<i2').tobytes())
 run(['-i',str(BASE/'voice.wav'),'-i',str(BASE/'music-original.wav'),'-filter_complex','[0:a]loudnorm=I=-17:TP=-2:LRA=7,volume=1.0[v];[1:a]volume=0.46[m];[v][m]amix=inputs=2:duration=first:normalize=0,alimiter=limit=0.89[a]','-map','[a]','-ar','48000',str(BASE/'soundtrack.wav')])
 (BASE/'voice-timing.json').write_text(json.dumps(timings,ensure_ascii=False,indent=2),encoding='utf-8')
 print(json.dumps(timings,ensure_ascii=True),flush=True)

def background():
 im=Image.new('RGB',(W,H));d=ImageDraw.Draw(im)
 for y in range(H):
  p=y/H;d.line((0,y,W,y),fill=(int(8+5*p),int(24+14*p),int(36+13*p)))
 for j in range(4):d.arc((-400-j*100,-450-j*100,1000+j*100,1000+j*100),0,360,fill='#153b46',width=2)
 return im

def source(name,layout='screen'):
 im=Image.open(SOURCES/(name+'.jpg')).convert('RGB')
 if name=='diagnosis-create':
  if layout=='picker':im=im.crop((0,540,im.width,1065))
  else:im=im.crop((0,im.height-720,im.width,im.height))
 if name=='login':
  # Preserve the complete real sign-in form.
  return ImageOps.contain(im,(1760,744),Image.Resampling.LANCZOS)
 return ImageOps.fit(im,(1760,744),method=Image.Resampling.LANCZOS,centering=(.5,0))

def compose(i,s):
 chapter,name,dur,title,sub,layout=s
 im=background();d=ImageDraw.Draw(im)
 txt(d,'نظام إدارة العيادات',(1840,37),30,WHITE,True)
 d.text((80,42),'CLINIC / MANAGEMENT',font=ImageFont.truetype(FONT,22),fill=MINT)
 d.line((80,105,1840,105),fill='#36545f',width=2)
 overlay=Image.new('RGBA',(W,H));od=ImageDraw.Draw(overlay)
 if layout in ('intro','reveal','outro'):
  # Screenshots of the real website form the visual, with no invented interface panels.
  for k,(page,y,x) in enumerate([('appointments',210,80),('patients',455,160),('manager-dashboard',700,80)]):
   tile=ImageOps.fit(Image.open(SOURCES/(page+'.jpg')).convert('RGB'),(820,230),method=Image.Resampling.LANCZOS,centering=(.5,0))
   d.rounded_rectangle((x-5,y-5,x+825,y+235),16,fill=MINT if k==1 else '#385663')
   im.paste(tile,(x,y))
  d=ImageDraw.Draw(im)
  txt(d,'لأصحاب ومديري العيادات',(1820,215),31,MINT)
  if layout=='intro':
   txt(d,'عيادتك',(1820,312),112,WHITE,True)
   txt(d,'مشغولة؟',(1820,450),112,GOLD,True)
   txt(d,'مواعيد. مرضى. ملفات. حسابات.',(1820,630),37,MUTED)
   txt(d,'خلّي الصورة أوضح.',(1820,715),51,WHITE,True)
  elif layout=='reveal':
   txt(d,'كل التفاصيل',(1820,315),84,WHITE,True)
   txt(d,'في مكان واحد.',(1820,430),84,MINT,True)
   txt(d,'من أول حجز... لحد التقرير.',(1820,590),40,MUTED)
   d.rounded_rectangle((1120,720,1820,805),19,fill=GOLD)
   txt(d,'شوف البرنامج من الداخل',(1470,738),36,BG,True,'ma')
  else:
   txt(d,'وقتك',(1820,300),105,WHITE,True)
   txt(d,'لرعاية مرضاك.',(1820,430),85,MINT,True)
   txt(d,'وخلي الإدارة في مكان واحد.',(1820,590),40,MUTED)
   od.rounded_rectangle((1060,730,1820,830),20,fill=GOLD)
   txt(od,'احجز عرضًا تجريبيًا',(1440,751),43,BG,True,'ma')
   txt(d,'واكتشف المزايا بنفسك',(1820,870),32,MUTED)
 else:
  txt(d,chapters[chapter][1],(1835,113),30,MINT,True)
  d.rounded_rectangle((72,160,1848,920),20,fill='#8ba5ac')
  d.rounded_rectangle((76,164,1844,916),17,fill='#f8fafb')
  screen=source(name,layout)
  im.paste(screen,(80+(1760-screen.width)//2,168+(744-screen.height)//2))
  d=ImageDraw.Draw(im)
  # Benefit copy arrives independently over the moving screenshot.
  txt(od,title,(1835,939),46,WHITE,True)
  txt(od,sub,(1835,1002),27,MUTED)
  od.rounded_rectangle((80,952,265,1005),13,fill='#163d47')
  txt(od,f'{chapter:02d} / 10',(172,961),26,MINT,True,'ma')
 # Timeline segments communicate progress without obscuring the application.
 elapsed=sum(x[2] for x in shots[:i]);chapterStart=sum(c[0] for c in chapters[:chapter])
 for k,c in enumerate(chapters):
  start=sum(v[0] for v in chapters[:k]);x=80+int(1760*start/90);width=int(1760*c[0]/90)-5
  d.rounded_rectangle((x,1058,x+width,1064),3,fill=MINT if k<=chapter else '#304650')
 txt(d,'شاشات فعلية • بيانات تجريبية',(80,1014),19,MUTED,False,'la')
 path=BASE/f'frame-{i:02d}.png';front=BASE/f'title-{i:02d}.png'
 im.save(path);overlay.save(front)
 preview=Image.alpha_composite(im.convert('RGBA'),overlay).convert('RGB')
 preview.save(BASE/f'preview-{i:02d}.jpg',quality=92)
 return path,front,preview

def render():
 assert sum(c[0] for c in chapters)==90 and sum(s[2] for s in shots)==90
 for c in range(len(chapters)):assert sum(s[2] for s in shots if s[0]==c)==chapters[c][0]
 frames=[compose(i,s) for i,s in enumerate(shots)]
 board=Image.new('RGB',(960,270*6),BG)
 for j,i in enumerate([0,1,2,4,6,7,11,12,14,17,19,24]):board.paste(frames[i][2].resize((480,270)),((j%2)*480,(j//2)*270))
 board.save(BASE/'storyboard.jpg',quality=92)
 if '--preview' in sys.argv:return
 clips=[]
 for i,s in enumerate(shots):
  dur=s[2];count=int(dur*FPS);clip=BASE/f'clip-{i:02d}.mp4'
  if '--resume' in sys.argv and clip.exists() and clip.stat().st_size>10000:
   clips.append(clip);continue
  # Gentle camera movement and a separate animated Arabic caption layer.
  vf=f"[0:v]zoompan=z='1.0+0.018*on/{count}':x='(iw-iw/zoom)*0.5':y='(ih-ih/zoom)*0.35':d={count}:s=1920x1080:fps=24[v];[1:v]format=rgba,fade=t=in:st=0:d=0.35:alpha=1[copy];[v][copy]overlay=x=0:y='14*max(0,1-t/0.45)':shortest=1,fade=t=in:st=0:d=0.12:color=0x091b26,fade=t=out:st={dur-.12}:d=0.12:color=0x091b26,format=yuv420p[out]"
  run(['-i',str(frames[i][0]),'-loop','1','-framerate','24','-i',str(frames[i][1]),'-filter_complex',vf,'-map','[out]','-t',str(dur),'-c:v','libx264','-preset','veryfast','-crf','18',str(clip)])
  clips.append(clip);print(f'Encoded {i+1}/{len(shots)}',flush=True)
 (BASE/'clips.txt').write_text('\n'.join("file '%s'"%p.name for p in clips))
 target=BASE/'Clinic-Real-Pages-90s-AR.mp4'
 run(['-f','concat','-safe','0','-i',str(BASE/'clips.txt'),'-i',str(BASE/'soundtrack.wav'),'-map','0:v:0','-map','1:a:0','-c:v','copy','-c:a','aac','-b:a','192k','-t','90','-movflags','+faststart',str(target)])
 result=subprocess.run([FF,'-hide_banner','-i',str(target),'-af','volumedetect','-f','null','-'],capture_output=True)
 (BASE/'verification.txt').write_text(result.stderr.decode(errors='replace'),encoding='utf-8');result.check_returncode()
 for t in (1.5,4.5,17,31,47,63,73,87):run(['-ss',str(t),'-i',str(target),'-frames:v','1',str(BASE/f'check-{t}.jpg')])
 (BASE/'shot-list.json').write_text(json.dumps(shots,ensure_ascii=False,indent=2),encoding='utf-8')
 print('VERIFIED',target,target.stat().st_size,flush=True)

if __name__=='__main__':
 BASE.mkdir(exist_ok=True)
 (BASE/'script-ar.txt').write_text('\n\n'.join(f'{sum(x[0] for x in chapters[:i]):02d}–{sum(x[0] for x in chapters[:i+1]):02d} ثانية | {c[1]}\n{c[2]}' for i,c in enumerate(chapters)),encoding='utf-8')
 if '--preview' in sys.argv:render()
 elif '--audio' in sys.argv:
  asyncio.run(voices());audio();print('Audio ready',flush=True)
 else:
  if not (BASE/'soundtrack.wav').exists():asyncio.run(voices());audio()
  render()
