# โปรเจกต์ Unity ของเกม

ซอร์สโค้ดของต้นแบบ VR Fire Safety Training (SE-02) ใช้ Unity **6000.3.31f1** และ URP 17.3 เป้าหมายคือ Meta Quest 2

## มีอะไรในโฟลเดอร์นี้

| ส่วน | ตำแหน่ง |
| --- | --- |
| กฎการฝึก ไม่พึ่ง Unity | `Assets/FireSafetyTraining/Scripts/Core` |
| ด่าน เมนู และฉากที่สร้างด้วยโค้ด | `Assets/FireSafetyTraining/Scripts/Program` |
| การฉีดถัง คะแนน และการบันทึกผล | `Assets/FireSafetyTraining/Scripts/Gameplay` |
| ฉากเริ่มต้นและฉากฝึกอิสระ 4 ที่ | `Assets/FireSafetyTraining/Scenes` |
| ชุดตรวจกฎแบบเร็ว 30 กรณี | `Tools/CoreTestRunner` |

มีบทเรียน L0 ด่านดับเพลิง F1–F4 ด่านอพยพ E1–E3 และฝึกอิสระ 4 ที่ เนื้อหาทุกด่านยังเป็นฉบับร่าง รอผู้เชี่ยวชาญตรวจ และยังไม่ได้ทดสอบบนแว่นจริง

## สิ่งที่ไม่ได้รวมไว้

โมเดล 3 มิติจาก Unity Asset Store ไม่อยู่ใน repository นี้ เพราะสัญญาอนุญาตไม่ให้เผยแพร่เป็นไฟล์ เกมยังเปิดเล่นได้ครบทุกด่าน โดยใช้รูปทรงพื้นฐานแทนโมเดล ภาพจึงเรียบกว่ารุ่นที่ผู้จัดทำใช้

## วิธีเปิด

1. ใน Unity Hub เลือก **Add project from disk** แล้วเลือกโฟลเดอร์ `unity`
2. รอ Unity ดาวน์โหลด package ครั้งแรกอาจใช้เวลาหลายนาที
3. เปิด `Assets/FireSafetyTraining/Scenes/TrainingProgram.unity` แล้วกด Play
4. สร้าง APK ได้จากเมนู **Tools → Fire Safety Training → Build Quest APK**

เล่นบนจอคอมได้โดยไม่ต้องมีแว่น กด Tab ในเกมเพื่อดูวิธีเล่น

## ตรวจกฎ

```powershell
powershell -ExecutionPolicy Bypass -File Tools/CoreTestRunner/run-tests.ps1
```

## สิทธิ์ของส่วนประกอบภายนอก

- ฟอนต์ Sarabun โดย The Sarabun Project Authors ใช้ SIL Open Font License 1.1 ข้อความเต็มอยู่ที่ `Assets/Resources/Fonts/Sarabun-OFL.txt` ไฟล์ `Sarabun-ThaiUI.ttf` ดัดแปลงจากฟอนต์นี้เพื่อจัดตำแหน่งวรรณยุกต์
- `Assets/Samples` เป็นชุดตัวอย่าง Starter Assets ของ XR Interaction Toolkit 3.3.2 จาก Unity ใช้ Unity Companion License
