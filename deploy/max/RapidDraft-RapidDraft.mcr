macroScript RapidDraft
category:"RapidDraft"
internalCategory:"RapidDraft"
toolTip:"kavin_shi‘s 施工图绘制系统"
buttonText:"kavin_shi‘s 施工图绘制系统"
icon:#("Kavin3AD", 1)
(
    on execute do
    (
        format "[3AD] Toolbar command invoked.\n"
        try
        (
            local installDirectory = (getDir #maxRoot) + "\\scripts\\RapidDraft\\"
            local startupScript = installDirectory + "RapidDraft.Main.ms"
            if not doesFileExist startupScript do
            (
                installDirectory = (getDir #scripts) + "\\RapidDraft\\"
                startupScript = installDirectory + "RapidDraft.Main.ms"
            )
            if not doesFileExist startupScript then
                messageBox ("找不到 3AD 启动脚本。\n\n" + startupScript) title:"3AD"
            else
            (
                format "[3AD] Loading %\n" startupScript
                fileIn startupScript
            )
        )
        catch
        (
            local err = getCurrentException() as string
            format "[3AD] Macro failed: %\n" err
            messageBox ("3AD 启动失败：\n\n" + err) title:"3AD"
        )
    )
)
