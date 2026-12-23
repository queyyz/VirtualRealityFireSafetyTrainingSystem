# Unit test ของกฎการฝึก

ชุดทดสอบนี้ตรวจกฎที่ไม่พึ่ง Unity ของต้นแบบเทียบกับ SRS ฉบับ 1.3 ชื่อเทสต์ตรงกับรหัสใน [กรณีทดสอบ](../docs/vv/test-cases/README.md)

ซอร์สโค้ดของเกมอยู่ในโฟลเดอร์ [`unity/`](../unity/README.md) ของ repository นี้

## วิธีรัน

ต้องมี .NET SDK 11 ตั้ง `VRFS_CORE_DIR` เป็นโฟลเดอร์กฎของเกม แล้วรันจากโฟลเดอร์หลักของ repository

```powershell
$env:VRFS_CORE_DIR = "$PWD/unity/Assets/FireSafetyTraining/Scripts/Core"
dotnet test tests/VRFireSafety.Core.Tests --collect "XPlat Code Coverage"
```

ถ้า repo อยู่ในโฟลเดอร์ที่ path ยาวมาก ให้เพิ่ม `--artifacts-path C:/temp/vrfs`

ผลล่าสุดและข้อบกพร่องที่พบอยู่ใน [รายงาน CP3](../docs/vv/cp3/02-unit-test-and-coverage.md) ถ้าใช้โค้ดก่อนแก้ DEF-02 ชุดทดสอบนี้จะคอมไพล์ไม่ผ่าน เพราะแบบคะแนนด่านอพยพรับรหัสด่านแล้ว
