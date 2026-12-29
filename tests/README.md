# Unit test ของกฎการฝึก

ชุดทดสอบนี้ตรวจกฎที่ไม่พึ่ง Unity ของต้นแบบเทียบกับ SRS ฉบับ 1.3 ชื่อเทสต์ตรงกับรหัสใน [กรณีทดสอบ](../docs/vv/test-cases/README.md)

ซอร์สโค้ดของเกมอยู่ในโฟลเดอร์ [`unity/`](../unity/README.md) ของ repository นี้

## วิธีรัน

ต้องมี .NET SDK 11 รันจากโฟลเดอร์หลักของ repository

```powershell
dotnet test tests/VRFireSafety.Core.Tests --collect "XPlat Code Coverage"
```

ถ้า repo อยู่ในโฟลเดอร์ที่ path ยาวมาก ให้เพิ่ม `--artifacts-path C:/temp/vrfs`

ถ้าต้องการทดสอบเกมสำเนาอื่น ให้ตั้ง `VRFS_CORE_DIR` เป็นโฟลเดอร์ `Assets/FireSafetyTraining/Scripts/Core` ของสำเนานั้นก่อน

## การรันใน CI

[`.github/workflows/test.yml`](../.github/workflows/test.yml) รันเมื่อเปิดหรือแก้ pull request และทุก push เข้า `main` ทั้ง unit test, integration test และการตรวจชุดข้อมูลทดสอบ ทุก job ต้องผ่านก่อน merge ใช้โค้ดเกมใน `unity/` ของ commit เดียวกัน จึงไม่ต้องใช้สิทธิ์เข้าคลังอื่น

กรณีที่ชนข้อบกพร่องที่บันทึกแล้วแสดงเป็น skipped จึงไม่ทำให้ CI ไม่ผ่าน ดู[วิธีรัน integration test](integration/README.md)

## ผลล่าสุด

รันล่าสุด 30 ธ.ค. 2569: ผ่าน 122 จาก 126 กรณี อีก 4 รอผู้เชี่ยวชาญ เมื่อ 24 ธ.ค. line coverage ของกฎระดับ 3 คือ 94.7% (605/639 บรรทัด 6 ไฟล์ ไม่รวม CsvExport.cs) ผลรอบแรกอยู่ใน [รายงาน CP3](../docs/vv/cp3/02-unit-test-and-coverage.md) ถ้าใช้โค้ดก่อนแก้ DEF-02 ชุดทดสอบนี้จะคอมไพล์ไม่ผ่าน เพราะแบบคะแนนด่านอพยพรับรหัสด่านแล้ว
