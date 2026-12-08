Clinic Management System — 90-second Arabic customer presentation

Final deliverable: Clinic-Real-Pages-90s-AR.mp4
Format: landscape, 1920 x 1080, H.264 / AAC, 24 fps.

This version uses real application screenshots with fictional demonstration records.
No generated clinical photographs or invented application interfaces are included.
Captures are in ../site-promo. New captures include invoices, invoice details,
the appointment calendar and diagnosis templates. The local preview used a
separate SQLite database, never the project's SQL Server connection.

Editorial changes from the 60-second version:
- A question-led opening and a screenshot montage.
- 25 shots across 11 narration sections, with exactly 90 seconds of picture.
- Larger benefit headlines with independently animated captions.
- Gentle camera movement and a chapter progress strip.
- New Egyptian Arabic narration, individually timed to each section.
- An original instrumental soundtrack and short transition chimes.
- A closing invitation to request a demo.

Files for review:
script-ar.txt: timed narration.
voice-timing.json: source speech durations and fitting factors.
shot-list.json: screen sequence, timing and on-screen copy.
storyboard.jpg: contact sheet.
verification.txt: complete final-file decoding and audio-level results.
build90.py: authoring and export script.

Rebuild in this workspace with the bundled Python 3.12 runtime:
C:/Users/DELL/.cache/codex-runtimes/codex-primary-runtime/dependencies/python/python.exe build90.py
The script uses the existing video libraries in
D:/project/Salon/demo-video-assets/promo-runtime.
--preview renders review images; --audio creates speech and music;
--resume reuses completed shot exports.
