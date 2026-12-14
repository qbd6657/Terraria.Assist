# 泰拉瑞亚辅助工具 · Terraria.Assist

[下载 Windows 启动器 / Download for Windows](https://github.com/qbd6657/Terraria.Assist/releases/latest/download/Terraria.Assist.2.80.exe)

适用于 Steam Windows 版 Terraria 1.4.6.1。支持钓鱼、建造、地图、收纳和战斗辅助。将下载的 EXE 放在 Terraria.exe 同一目录，保持 Steam 运行并启动辅助工具，在「设置 → 辅助功能」中选择功能。保留原版程序，建议先备份角色和世界。

A companion launcher for Terraria 1.4.6.1 on Steam for Windows. Includes fishing, building, map, storage and combat assistance. Place the launcher next to Terraria.exe and run it with Steam open. Keep the original executable and back up characters and worlds first.

## 构建与测试 / Build and test

Windows · .NET Framework x86 · XNA 4 · [Mono.Cecil license](src/cecil/LICENSE.txt)

~~~powershell
.\Build.ps1 -GameDirectory 'D:\steam\steamapps\common\Terraria'
.\Test.ps1 -GameDirectory 'D:\steam\steamapps\common\Terraria'
~~~
