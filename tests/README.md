# Unit test ของกฎการฝึก

ชุดทดสอบนี้ตรวจกฎที่ไม่พึ่ง Unity ของต้นแบบเทียบกับ SRS ฉบับ 1.3 ชื่อเทสต์ตรงกับรหัสใน [กรณีทดสอบ](../docs/vv/test-cases/README.md)

ซอร์สโค้ดของเกมอยู่ในคลังส่วนตัว ไม่ได้คัดลอกมาไว้ที่นี่ ต้องมีสำเนาของเกมในเครื่องก่อนจึงจะรันได้

## วิธีรัน

ต้องมี .NET SDK 11 ตั้ง `VRFS_CORE_DIR` เป็นโฟลเดอร์ `Assets/FireSafetyTraining/Scripts/Core` ของโครงการเกม

```powershell
$env:VRFS_CORE_DIR = "C:/path/to/game/Assets/FireSafetyTraining/Scripts/Core"
dotnet test tests/VRFireSafety.Core.Tests --collect "XPlat Code Coverage"
```

ถ้า repo อยู่ในโฟลเดอร์ที่ path ยาวมาก ให้เพิ่ม `--artifacts-path C:/temp/vrfs`

## การรันใน CI

[`.github/workflows/test.yml`](../.github/workflows/test.yml) รันชุดนี้เมื่อเปิด pull request จาก branch ใน repository นี้ และทุก push เข้า `main` โดยดึงเฉพาะโฟลเดอร์กฎจากคลังส่วนตัวด้วย deploy key แบบอ่านอย่างเดียว ที่เก็บใน secret ชื่อ `GAME_DEPLOY_KEY`

CI ใช้ commit ของเกมที่ระบุใน `ref` เมื่อกฎในเกมเปลี่ยน ให้แก้ `ref` ผ่าน pull request pull request จาก fork จะไม่ผ่านขั้นนี้ เพราะ GitHub ไม่ส่ง secret ให้ และโค้ดใน pull request อ่านโฟลเดอร์กฎได้ขณะรัน จึงต้องให้สิทธิ์เขียน repository นี้เฉพาะผู้จัดทำ

## ผลล่าสุด

ผลล่าสุดและข้อบกพร่องที่พบอยู่ใน [รายงาน CP3](../docs/vv/cp3/02-unit-test-and-coverage.md) ถ้าใช้โค้ดก่อนแก้ DEF-02 ชุดทดสอบนี้จะคอมไพล์ไม่ผ่าน เพราะแบบคะแนนด่านอพยพรับรหัสด่านแล้ว
