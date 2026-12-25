# Simulant（仿生石）相容適配

DACT 只提供使用者自行匯入的 Simulant 的執行時適配（0.4.3.0 起支援 v0.0.4.2，台服 1.0.0.11 起增加 v0.1.0.0，台服 1.0.2.0 起增加 v0.4.0.0，台服 1.0.2.1 之後增加 v0.5.0.0）。未安裝時不顯示入口、推薦或專屬許可權項；產品不下載、不捆綁 Simulant。

## 使用者手動匯入

1. 使用者自行取得原版 `Simulant.dll`，透過 DACT 現有「安裝 DLL / ZIP」匯入。
2. 手動匯入後彈出授權提示，確認前保持禁用；確認後才進入對應 Host。擴充套件頁提供啟停、開啟原版配置及垃圾桶圖示刪除按鈕。刪除前正常停止對應 Host，原檔案移入備份目錄。Simulant 在共享 Host 中排在 PostNamazu、MnFeN Triggernometry 兩項依賴之後載入。
3. 在同頁許可權區啟用 Simulant 的「原生遊戲記憶體」，以及 PostNamazu 的「遊戲命令」「原生遊戲記憶體」。原有完整許可權決定不會自動為 Simulant 授權。
4. 開啟原版配置，CSV 載入完成後由使用者手動初始化。安裝、啟用、開啟配置均不會自動初始化或開啟防火牆。
5. 簽名掃描出現失敗或空結果時，初始化保持失敗，原版介面顯示具體地址錯誤。
6. 退出遊戲前先停止模擬，再取消“啟用防火牆”，確認收發包恢復後退出遊戲。“退出模擬”僅返回真實區域，不會關閉防火牆。

## 已驗證版本與實現

離線驗證使用上游 v0.0.4.2，DLL 大小 28,793,856 位元組，SHA-256：
`12F31A446D6F137A7D0B39939F9E0361240D9209AC3677624FF95431C2578467`。
安裝器保留使用者原始 DLL，Host 在載入時轉換舊版 WinForms NRBF 資源，繼續禁用 BinaryFormatter；內嵌 CSV 與原版模擬邏輯保留。

FFXIV facade 同步繫結，替換 ACT 狀態標籤無限輪詢及對應的無效退訂。解除安裝仍執行原版防火牆恢復，最多等待 5 秒，再解除安裝 PostNamazu。
原生初始化和防火牆啟用同時要求 Simulant 自身原生記憶體許可權與 PostNamazu 的兩項原生執行許可權。

函式入口被已有 Hook 改寫時，原版基於實時記憶體的掃描可能找不到 OnSendPacketFuncPtr / ActionManager.UpdateFuncPtr。僅對這兩項失敗增加原始遊戲映像回查：PE 頭和映像大小必須一致（ImageBase 只允許原值或實際 ASLR 基址），簽名必須唯一，執行時函式體必須保持一致，入口只接受已知 E9 / FF25 / FF2425 跳轉。其他不匹配仍中止初始化。
發包防火牆把已有跳轉轉換為指向原目標的絕對跳轉後放入程式碼洞，保留 Hook 鏈；用於恢復入口的原始備份不變。程式碼洞分配在入口附近，入口只寫入 5 位元組 E9，避免原版 15 位元組覆蓋破壞已有 Hook 返回到 +7 / +10 的位置。開啟前檢查入口，先安裝發包 Hook；後續失敗時恢復已修改的收發包入口。
2026-09-14 實機確認修復後的地址掃描為 64/64，初始化成功。首次防火牆測試暴露了 15 位元組覆蓋與已有回跳位置衝突導致的崩潰；短入口修訂透過測試程序內真實執行的心跳放行、普通包攔截和恢復迴歸。使用者已確認修訂版初始化和防火牆開啟成功；只讀檢查確認 5 位元組發包入口及收包攔截補丁生效。02:59:02.8 使用者日誌顯示收發包 Hook 和防火牆均關閉，隨後只讀快照確認原有發包 Hook 和收包入口指令恢復，遊戲程序仍在執行。

地圖列表開頭是上游預留的空名稱記錄。勾選“僅顯示含預設區域”可顯示 755、1122、1238、1363 四個區域；已驗證 1122 的兩個模擬預設可選擇。按使用者要求保留原版預設篩選行為。
使用者另反饋實機勾選篩選時視窗短暫無響應，隨後明確確認已自行恢復正常；暫未確定卡頓原因，未據此修改篩選邏輯。

開始按鈕現在要求初始化、防火牆和模擬區域均就緒，階段切換已結束，且遊戲當前地圖與預設一致。原版只憑已選預設即可啟動，曾在進入副本前或返回旅店後仍顯示“模擬已開始”。不滿足條件時保留當前會話並提示原因，不自動切換地圖；載入區域時新增請求日誌。修訂版實機於 03:13:04 收到載入 1122 請求，隨後只讀檢查確認遊戲地圖由 177 變為 1122；使用者明確說明此前是操作問題。使用者隨後確認歐米茄絕境 P6 宇宙天箭正常，日誌包含先內側和先外側多次啟動、停止。

原版 v0.0.4.2 的 P3 螢幕探測描述為“佔位符”，`U6b3_屏幕探测Logic.OnStart()` 和 `OnStop()` 均直接丟擲 `NotImplementedException`；已核對原版 DLL 的 IL 與原始碼，和實機錯誤一致。這是上游尚未實現的預設，DACT 相容適配不包含補寫其機制；P3 地圖/階段載入與 P3 機制可用性應分別判斷。

絕伊甸 P5 地火曾在生成 EObj 後立即查詢實體時報找不到物件，導致整條時間軸中斷；只讀檢查確認遊戲中已有 BaseId 2014199 的場景物件。Host 實體增量約每 30 毫秒同步，無法滿足原版生成後立刻回查的要求。原生掃描完成後，Simulant 的實體列舉改用原版 GameObjectManager / GameObjectPtrs 直接讀取即時列表，保留自身及 PostNamazu 的許可權檢查；掃描前仍使用 Triggernometry 原有列表。迴歸透過原版 DLL 和託管記憶體夾具驗證無 IPC 更新時新 EObj 可立即查詢、撤銷許可權後不讀取。53f5306 修訂已覆蓋本機，重啟後確認實際 Host 為該修訂並進入區域 1238；使用者隨後明確反饋“沒問題了”，絕伊甸 P5 地火本輪實測透過。

上游釋出說明標註 7.55。本機國服 `2026.09.01.0000.0000`（7.56）的磁碟 `.text` 節中，原版 DLL 的 64 組簽名全部存在唯一匹配；這是靜態檢查，不驗證執行時記憶體佈局、地圖切換、實體生成或防火牆恢復。
上游目前沒有宣告許可證，未確認作者對適配的授權；DACT 僅提供相容程式碼，不重新分發其原始碼或 DLL。

## v0.1.0.0（已适配，尚未在游戏内验证）

上游在 2026-11-14 发布 v0.1.0.0（DLL 29,295,104 字节，SHA-256
`00D06324641A00DC087D52BD4F2D7C55E5598CD92AF944207AC7C6C1F6F6A81F`）。对照 v0.0.4.2 共 40 个提交、208 个文件：
防火墙改为按 Hook 记录状态（`HookState`），卸载流程重写，新增进程与区域订阅、自动更新、全局配置文件，
所有原生调用改走鲶鱼精邮差的调用调度器。

DACT 从 1.0.0.10 起同时支持 v0.0.4.2 和 v0.1.0.0，按程序集版本选择对应的一组补丁；高于 v0.1.0.0 的版本仍然
不加载并说明原因。**以下适配只做了静态验证（改写后检查 IL，不加载、不运行新版 DLL），初始化、防火墙开启
与关闭、切图、小队模拟都还没有在游戏里验证过。**

### 鲶鱼精邮差

v0.1.0.0 要求邮差 1.3.6.7：检查程序集版本，并反射读取 `State` 和 `CallScheduler`，原生调用全部经
`PostNamazu.Call / DirectCall / ExecuteInFrameLock`。这些接口上游在 2026 年 5 月合入 master，但正式发布仍是
不含它们的 1.3.6.6，仓库里也没有 1.3.6.7 这个版本号。

- DACT 随包的邮差改为从上游 master（提交 `521007c86343782c6bc9a52d5e192e520fcf32ca`）按上游 CI 的步骤自行构建，
  构建脚本是 `tools/build-postnamazu-snapshot.ps1`。它的类型和 `PostNamazu` 类成员与外面流通的 1.3.6.7 构建
  完全一致，版本号保持源码里声明的 1.3.6.6，DACT 不替上游编造版本号。
- 因此仿生石的版本要求由 1.3.6.7 放宽为 1.3.6.6；没有调度器的邮差仍会被上游自己对 `CallScheduler` 的检查拒绝。
- 随包门禁（`tools/sync-bundled-act-plugins.ps1`）固定这份构建的哈希，并关闭它的在线更新（官方 1.3.6.6 版本号
  相同，在线检查会把没有调度器的官方包换回来）。上游一旦发布比 1.3.6.6 更新的正式版，门禁会失败，提醒换回官方包。
- 改写器对邮差的适配本来就同时接受 1.3.6.6 与 1.3.6.7 两种结构，这份构建按后者处理，离线回归全部通过。

### 与 v0.0.4.2 不同的补丁

| 位置 | v0.1.0.0 的做法 |
| --- | --- |
| `PluginHost.Attach` | 仍替换为直接绑定（上游要等 ACT 状态标签出现 STARTED，门面上永远等不到）。上游在同一处订阅区域变化，用来让已生成实体和模拟小队的地址失效；门面不发这个事件，改由 DACT 把自己收到的区域变化转给上游的处理函数。进程变化不需要转发：Host 不会比游戏进程活得更久 |
| `PluginHost.Dispose` | 不再需要补丁。上游只退订它记录为已订阅的对象，而现在没有任何订阅 |
| `FirewallService.SendHookEnableCore` | 三处入口补丁按新结构重做，作用不变：已有跳转改为指向原目标的绝对跳转后放入代码洞、代码洞就近分配、入口只写 5 字节。上游仍然抄 15 字节并覆盖 15 字节 |
| `FirewallService.Enable` | 保留上游新增的失败回滚，只在最前面检查发包入口是否是可处理的形态，先于任何写入 |
| `NamazuInterop.Init` | 权限检查不变；版本要求放宽见上 |
| `PluginUpdater.RunAsync` | 改为什么都不做。上游每次启动检查 GitHub，默认还会原地替换自己的 DLL——在 DACT 里那是用户导入并授权了原生内存的那一份，而更新的版本在适配前本来就不会被加载 |
| `PluginHost` 的配置路径 | 由程序目录改到 ACT 数据目录。Host 的程序目录按 DACT 版本区分，配置会随 DACT 更新丢失 |

签名校验、开始模拟前的就绪检查、加载区域的日志、实体即时读取四处补丁两个版本通用。上游新增了
`GetStartBlockReason`、`EnableWithRollback` 和 `EntityRegistry`，其中后两项已经让 DACT 少做了事，前一项和实体读取
是否还需要 DACT 的补丁，留到游戏内验证时再判断。

### 已知情况

- `SuspendNetworkTimeout` 反射解析插件的私有字段 `_dataCollection._monitor`。DACT 的门面没有这些字段，调用会抛出；
  上游已捕获并只记一条警告，不影响开启防火墙。
- 仿生石界面里的检查更新、安装更新按钮在 DACT 下不起作用。要换版本，请删除扩展后重新导入 DACT 已适配的版本。
- 触发器里如果按「邮差版本 ≥ 1.3.6.7」判断是否可用调度器接口，在 DACT 下会判断为不满足，尽管接口是有的。
- 新增的原生功能（模拟小队写入 GroupManager / UIState、UpdateParty / UpdateHate 包、网络实体生成、场地标点）
  全部经邮差的内存接口执行，只能在游戏内验证。
- 上游主分支在 v0.1.0.0 之后又有十几个提交，引入 Lumina 读取游戏资源并删除了内嵌 CSV，下一个版本需要重新核对。
  v0.1.0.0 标签里没有许可证文件；主分支随后加入了 GPL-3.0 的 LICENSE。

## v0.4.0.0（已適配；離線驗證與國服本機遊戲內實測通過，台服尚未實測）

上游 v0.4.0.0（DLL 5,001,728 位元組，SHA-256
`9597A5497FFAB6F784B85883CED89D35CC37FF5FCA9CAE4E1F75DC7EF7C1CF5F`）不再依賴 PostNamazu 與 Triggernometry 的實體介面：
改用自帶的混合模式 `SimuMagic`（由 `GreyMagic` 改名而來，經 Costura 內嵌為 `costura64.simumagic.dll`）直接附加遊戲處理程序，
透過磁碟 EXE 掃描位址、以 Lumina 讀取用戶端遊戲資料，並直接讀取 `GameObjectManager` 實體表。

DACT 依組件版本（`0.4.0.0`）走獨立適配分支，同時保留 `v0.0.4.2` 與 `v0.1.0.0` 的原有修補；未核對的中間版本（`0.1.0.1`～`0.3.x`）與高於 `0.4.0.0` 的版本都在載入前拒絕並說明原因。

| 位置 | v0.4.0.0 的做法 |
| --- | --- |
| `costura64.simumagic.dll` | 與 PostNamazu 的 `GreyMagic` 相同，`SimuMagic.Executor` 呼叫了 .NET Framework 專屬的五參數 `EventWaitHandle` 建構函式。載入 Simulant 前先以 `dnlib` 改寫為 `EventWaitHandleAcl.Create` 並預先載入到同一個 `AssemblyLoadContext` |
| `PluginHost.RefreshXivPlugin` | 上游每秒輪詢檢查 `FFXIV_ACT_Plugin.PluginStarted` 與 `DataSubscription`。改為冪等綁定 `XivPluginInterop.plugin`，並透過 `SimulantCompatibility.ObserveZoneChanges` 接收 DACT 的切換地圖通知；`_subscribedXivPlugin` 保持為 `null`，避免 `Dispose` 存取空的 `DataSubscription` |
| `PluginHost.ReadGameProcess` / `UpdateGameProcess` / `RetryGameConnection` | 讀取遊戲處理程序改走 `SimulantCompatibility.GetStandaloneGameProcess`（只檢查 `simulant` 自己的 `NativeGameMemory` 權限，不再要求 PostNamazu 權限）；`UpdateGameProcess` 中的 `_subscribedXivPlugin` 改為讀取 `XivPluginInterop.plugin`；未授權時點擊重試連線會寫入提示日誌 |
| `GameInterop.Connect` | 入口加入 `SimulantCompatibility.EnsureStandaloneNativeAccess` 權限檢查，未授權時禁止附加遊戲處理程序 |
| `FirewallService.SendHookEnableCore` / `Enable` | 沿用 v0.1.0.0 的三處短跳與就近程式碼空洞修補及前置檢查，但記憶體讀取與處理程序控制代碼改走 Simulant 自己的 `GameInterop.Connection.Memory` 與獨立權限門檻，不再依賴 PostNamazu |
| `XivNetworkLog.WriteLine` | 上游透過反射讀取 `FFXIV_ACT_Plugin._iocContainer` 寫入模擬戰鬥日誌；改為依 `FFXIV_ACT_Plugin` 的 `ParseMediator.BeforeLogLineRead` 格式（`[HH:mm:ss.fff] <LogMessageType> <HexId>:<payload>`）直接派發到 Host 的 `FormActMain.ParseRawLogLine`，供同一 Host 內的 Triggernometry 觸發，同時不汙染真實的 `Network_*.log` |
| `PluginUpdater.RunAsync` / `PluginHost` 設定路徑 / `ZoneService.TryEnterTerritory` | 沿用 v0.1.0.0 的做法：停用自動更新、設定目錄重新導向到 ACT 資料目錄、保留區域載入追蹤日誌 |

### 已知情況與驗證紀錄（v0.4.0.0）

- 權限只需授予 Simulant 的「原生遊戲記憶體」，不再要求 PostNamazu 或 Triggernometry。
- Host 在只啟用 Simulant（未啟用 Triggernometry）時也會掛上空的 `BeforeLogLineRead` 訂閱，確保 `/e sim ...` 默語指令能透過 `OnLogLineRead` 到達 `SimCommandListener`。
- 2026-11-27 國服本機遊戲內實測（Debug 建置載入 `Simulant.dll` v0.4.0.0）：成功完成彈窗授權、預先載入 `SimuMagic` ACL 墊片、儲存設定至 DACT 的 `Config\Simulant.config.xml`、載入區域 1122 / 1238 並執行預設模擬（如 U7a P13 / P22），期間沒有 Simulant 錯誤或閃退。台服用戶端尚未實測。
- `GenerateActLogs`（實驗性模擬 ACT 日誌）在離線冒煙測試中已驗證依 `ParseMediator` 格式派發至 `FormActMain.OnLogLineRead`，尚未在遊戲內實測開啟該選項後的觸發器連動。

## v0.5.0.0（已適配；離線驗證與國服本機遊戲內實測通過，台服尚未實測）

上游 v0.5.0.0（DLL 5,427,200 位元組，SHA-256
`F3F1691BDB2378CFD46D4A433FBFA95B6DB663EEDA449D1E45F76F4001512698`）沿用獨立 `SimuMagic`、磁碟 EXE 掃描與 Lumina 讀取架構，但將防火牆重構為統一的 `Simulant.Game.Patch` 抽象，新增 `SendZonePacketFuncPtr` / `SendZonePacketImmediateFuncPtr` 共用發包程式碼空洞（4,496 位元組，含技能請求採集佇列），並在離線練習檢查中透過 `System.Management`（WMI）偵測 TCP 連線。

DACT 依組件版本（`0.5.0.0`）走獨立 `Patch` 防火牆分支，同時保留 `v0.0.4.2`、`v0.1.0.0`、`v0.4.0.0` 的原有修補；未核對的中間版本（`0.1.0.1`～`0.3.x`、`0.4.0.1`～`0.4.x`）與高於 `0.5.0.0` 的版本都在載入前拒絕並說明原因。

| 位置 | v0.5.0.0 的做法 |
| --- | --- |
| `Simulant.Game.Patch.Enable` | 程式碼空洞改由 `SimulantCompatibility.AllocateStandaloneSendHookMemory` 就近配置（`SimulantNearMemory.Allocate` 放寬至 64 KiB 並按 4 KiB 分頁向上對齊）；寫入前呼叫 `PrepareStandalonePatchEntry`，把三處發包函式的 `FF 25` 跳轉改為 5 位元組 `E9` 近跳，並同步截斷 `OriginalBytes` 供 `RestoreEntry` 精確還原，其餘修補保持原樣 |
| `FirewallService.AppendSendTrampoline` | 改為 `SimulantCompatibility.AppendStandaloneSendTrampoline`：函式入口沒有被其他插件掛鉤時沿用上游的磁碟預期位元組與回跳；已被掛鉤時自動重新定位原有跳轉，保留原掛鉤鏈 |
| `FirewallService.Enable` | 入口加入 `SimulantCompatibility.ValidateStandalonePatchSendHookEntries`，寫入任何掛鉤前先校驗發包入口形態與獨立原生記憶體權限 |
| `ZoneService.HasTcpConnection` | 上游依賴 .NET Framework 的 `System.Management` 查詢 WMI；改為 `SimulantCompatibility.HasTcpConnection`，直接呼叫 `iphlpapi.dll` 的 `GetExtendedTcpTable` 檢查 IPv4/IPv6 連線 |
| 其餘修補 | 沿用 v0.4.0.0 |

## 維護者驗證

常規 Package / Host smoke 覆蓋手動匯入前無安裝記錄、專用分類、預設許可權、全部 8 種許可權組合與簽名檢查。
使用維護者自行提供的固定原版 DLL 執行整合測試：

```powershell
$env:ACTCOMPAT_SIMULANT_DLL = '绝对路径\Simulant.dll'
& 'tests/DalamudActCompat.PackageSmokeTests/bin/Release/net10.0-windows/DalamudActCompat.PackageSmokeTests.exe'
& 'tests/DalamudActCompat.HostSmokeTests/bin/Release/net10.0-windows/DalamudActCompat.HostSmokeTests.exe' `
  --simulant $env:ACTCOMPAT_SIMULANT_DLL 'vendor/BundledActPlugins'
```

測試載入真實 PostNamazu、Triggernometry 和 Simulant，驗證原版介面、CSV、依賴順序、缺失授權/遊戲程序時的錯誤、Triggernometry 回撥、ACT 日誌、實體地址與正常解除安裝。CI 中下載的固定 DLL 僅作為臨時測試輸入，不進入產品包。
啟動條件迴歸覆蓋正確區域、未載入、載入中、地圖不匹配和防火牆關閉；原版點選處理函式在未初始化時不會建立會話。原生迴歸僅在測試程序內分配合成函式，復現 FF2425 Hook 返回到入口 +10 的情況，不修改遊戲程序。遊戲內初始化、防火牆開啟/關閉恢復、地圖切換及 P6 宇宙天箭已驗證；不據此宣稱所有區域和預設均已驗收。
