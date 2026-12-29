# 注音小鍵盤

緊湊的黑暗模式 Windows 螢幕鍵盤，有五排鍵帽與右上角的最小化按鈕，顯示台灣標準注音（大千配置）與英文字母。預設為大尺寸 840 × 293，點按時保留原本程式的焦點，直接模擬實體鍵盤按鍵。

**[下載 Windows 版 ZIP](https://github.com/xup61069/ZhuyinOnScreenKeyboard/releases/latest/download/ZhuyinKeyboard.zip)**　·　[版本紀錄](https://github.com/xup61069/ZhuyinOnScreenKeyboard/releases)

![注音模式，數字列保留選字提示](assets/keyboard-preview.png)

![英文模式，Shift 顯示目前為英文](assets/keyboard-preview.English.png)

## 開啟

下載並解壓縮 `ZhuyinKeyboard.zip`，執行資料夾中的 `ZhuyinKeyboard.exe`。自行建置時，程式位於 `bin\`。Windows 10／11 使用內建的 .NET Framework 4.8，不需要安裝第三方套件。請將旁邊的 `ZhuyinKeyboard.exe.config` 一起保留。

啟動後鍵盤先隱藏，只在工作列顯示圖示。點一下圖示顯示鍵盤，再點一下隱藏，原本的輸入焦點和游標位置會保留。隱藏時程式仍在執行；從鍵盤右鍵選單或工作列右鍵選單關閉才會結束。

在鍵盤上按右鍵，勾選「開機自動啟動」，往後登入 Windows 就會自動啟動並保持隱藏；取消勾選即可停用。設定只套用目前 Windows 使用者，不需要系統管理員權限。請保留程式所在位置；移動程式後可重新勾選，更新啟動路徑。

要在結束程式後仍保留圖示，對工作列圖示按右鍵，選「釘選到工作列」。再次點選已釘選的圖示即可開啟。重複執行同一個程式也會切換現有鍵盤的顯示／隱藏，不會開出多份鍵盤。

1. 選擇 Windows 的注音輸入法，使用標準／大千配置；目前已用這台電腦安裝的「靈犀注音」驗證 Shift 中英切換。
2. 點選記事本、瀏覽器或其他程式的文字輸入位置。
3. 按小鍵盤上的注音鍵；空白鍵送出第一聲或選字，方向鍵及 Enter 可配合系統候選字視窗使用。

鍵盤本身不轉換中文字、不記錄輸入內容，也不讀取剪貼簿。字詞轉換及候選字視窗都由目前使用的 Windows 輸入法提供。使用英文或其他輸入法時，送出對應的實體鍵位。

## 鍵帽跟著輸入模式切換

左右 Shift 上的「中」或「英」代表目前模式。點一下 Shift 切換注音輸入法的中英文模式，使用實體 Shift 或切換輸入框時，鍵帽也會跟著更新。

- 注音模式放大顯示注音符號和聲調，第一排保留小數字方便選字。
- 英文模式顯示英文字母、數字和標點。Caps Lock 及按住 Shift 會改變大小寫，按住 Shift 也會顯示上排符號。
- 點選 Ctrl、Alt 或 Win 後，鍵帽暫時顯示英文快捷鍵。換到其他視窗或 Windows 能辨識的其他輸入框時，會取消待用的快捷鍵。長按組合鍵的最後一鍵只會觸發一次。
- 若 Windows 已切到獨立的英文鍵盤配置，請用 Win 加 Space 選回注音輸入法。此時單按 Shift 無法切回注音。
- 介面依據目前輸入框回報的台灣中文或英文輸入狀態顯示。其他語系、無法讀取狀態或目標程式暫時沒回應時，會顯示中英雙標示。未使用大千配置或輸入法回報有誤時，標示可能與實際輸出不同。

## 操作

| 操作 | 功能 |
| --- | --- |
| 拖曳鍵盤外緣或鍵帽間隙 | 移動視窗 |
| 在鍵盤上按滑鼠右鍵 | 開啟置頂、開機啟動、尺寸與關閉選單 |
| 右鍵 → 開機自動啟動 | 勾選啟用，取消勾選停用；啟動後先隱藏 |
| 點工作列鍵盤圖示 | 顯示／隱藏鍵盤，不移動原本的輸入游標 |
| 右上角 − | 將鍵盤收回工作列，保留原輸入欄位的焦點 |
| 右鍵 → 隱藏 | 隱藏鍵盤，保留工作列圖示 |
| 右鍵 → 小／中／大 | 600 × 216、690 × 244、840 × 293，依螢幕 DPI 縮放 |
| Win 再 Space | 切換 Windows 輸入法 |
| Shift | 點一下並放開，切換注音中英模式。按住 0.4 秒可搭配其他按鍵，放開即釋放 |
| 字母／數字／注音／標點／空白／Tab／Enter／Esc | 按下立即輸入，按住依 Windows 鍵盤重複延遲與速度連續輸入 |
| ←／↑／↓／→ | 按下移動一次，按住連續移動游標或操作輸入法候選字 |
| Backspace | 按下先刪一個字元，按住連續刪除 |
| Ctrl／Alt／Win | 點一下預備組合鍵，再點另一顆鍵；完成後自動取消，再點相同修飾鍵也可取消 |
| Caps | 切換 Caps Lock，大寫鎖定時亮起標示 |
| 右鍵 → 關閉 | 關閉鍵盤 |

例如：點 `Ctrl` 再點 `A` 可全選；按住實體鍵盤的 `Shift` 再點 `1` 可輸入 `!`（在英文模式）。螢幕上的兩顆 Shift 都送出實體右 Shift，支援靈犀注音的中英切換；切換方式依輸入法的右 Shift 設定。按住螢幕 Shift 時也能搭配實體鍵盤輸入，放開後不會鎖定下一顆鍵。移出 Shift 鍵帽、失去滑鼠擷取、切換視窗或關閉鍵盤時，會釋放由程式按下的 Shift，不釋放原本就由使用者按住的實體 Shift。

長按時放開按鍵、移出鍵帽、失去滑鼠擷取、切換前景視窗，或隱藏／關閉鍵盤，都會停止連續輸入。Shift、Ctrl、Alt、Win 和 Caps 不會長按反覆切換。

鍵盤不搶焦點，因此主要使用滑鼠或觸控操作。候選字可用數字、方向鍵、空白與 Enter 操作。應用程式不會要求系統管理員權限；一般權限的鍵盤無法傳送按鍵給權限較高的程式，這是 Windows 的輸入權限限制。

## 建置與驗證

在專案目錄開啟 PowerShell：

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1 -Test -Preview
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1 -Test -Integration
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1 -Ime
powershell -NoProfile -ExecutionPolicy Bypass -File .\tests\TaskbarSmoke.ps1
```

使用 Windows 內建 .NET Framework C# 編譯器，不需要 NuGet 或 .NET SDK。輸出在 `bin\`；預覽圖在 `artifacts\keyboard-preview.png`、`artifacts\keyboard-preview.English.png`、`artifacts\keyboard-preview.Unknown.png`。

`TaskbarSmoke.ps1` 需先關閉鍵盤再執行；它會實際操作 Windows 工作列圖示，驗證預設隱藏、顯示／隱藏與重複執行的單一實例行為，完成後保留程式在背景執行、鍵盤隱藏。重複的 `--startup` 啟動不會切換現有鍵盤。

`-Ime` 會在專用文字視窗使用目前安裝的台灣注音輸入法，檢查兩顆 Shift 切換後的實際輸出是否在中文組字（如「ㄅ」或預組字「不」）與數字「1」之間切換，核對鍵帽顯示，並驗證組合鍵、長按釋放與連續點按。測試文字框使用獨立 UI 執行緒，不改寫輸入法設定。

測試涵蓋完整注音／聲調配置、Shift 單按與釋放、組合鍵送出順序、保留實體修飾鍵、輸入失敗、Win32 結構大小、不啟用視窗及不同尺寸的配置。整合測試會短暫開啟專用文字視窗，以英文配置驗證 Shift、大小寫、退格、字母、數字、標點、空白及 Enter 的長按重複、四向游標連續移動、鬆開及切換視窗後停止，以及工作列顯示／隱藏、置頂、縮放和點鍵時的焦點保留；每次輸入前確認焦點仍在測試視窗，結束後還原輸入語言及原先的前景視窗。請先放開實體修飾鍵；測試期間勿切換視窗。背景或受限桌面可能無法啟用測試視窗，請在一般桌面的 PowerShell 執行整合測試。注音選字需另外搭配實際使用的注音輸入法驗證。

## 官方參考

- [Microsoft 繁體中文輸入法：標準配置、中英切換與候選字操作](https://support.microsoft.com/zh-tw/windows/hardware/input-devices/microsoft-traditional-chinese-ime)
- [SendInput 與 Windows 輸入權限限制](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-sendinput)
- [WM_MOUSEACTIVATE 與保留原視窗焦點](https://learn.microsoft.com/en-us/windows/win32/inputdev/wm-mouseactivate)
- [Windows 工作列按鈕與通知區](https://learn.microsoft.com/en-us/windows/win32/shell/taskbar)
