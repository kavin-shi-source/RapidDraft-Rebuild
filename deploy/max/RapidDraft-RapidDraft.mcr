macroScript RapidDraft
category:"RapidDraft"
internalCategory:"RapidDraft"
toolTip:"kavin_shi‘s 施工图绘制系统"
buttonText:"kavin_shi‘s 施工图绘制系统"
icon:#("Kavin3AD", 1)
(
    on execute do
    (
        local installDirectory = (getDir #scripts) + "\\RapidDraft\\"
        local startupScript = installDirectory + "RapidDraft.Main.ms"

        if not doesFileExist startupScript then
        (
            messageBox ("找不到 RapidDraft 启动脚本。\n\n请检查安装目录：\n" + installDirectory) title:"RapidDraft"
        )
        else
        (
            try
            (
                fileIn startupScript
            )
            catch
            (
                messageBox ("RapidDraft 启动失败：\n\n" + (getCurrentException() as string)) title:"RapidDraft"
            )
        )
    )
)
