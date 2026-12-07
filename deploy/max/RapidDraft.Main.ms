-- =====================================================================
-- RapidDraft.Main.ms — 3ds Max 侧入口（RapidDraft 施工图绘制系统 复刻版）
--
-- 职责：提取选中对象轮廓 → 写 ContourDocument JSON → 启动 WPF 宿主 → 托管管道。
-- 用法：由宏 RapidDraft-RapidDraft.mcr 的 fileIn 调用；也可在 Max 监听器直接 fileIn。
--
-- ⚠ v1 说明：轮廓提取当前为「按视图投影包围盒矩形」（每对象每视图一个矩形）。
--    更精确的 mesh 剪影 / 隐藏线提取在后续版本用 C++ .dlu 或更精细的 MAXScript 实现。
--    需要 3ds Max 实测验证（本文件由代码生成，未经 Max 运行校验）。
-- =====================================================================

global RapidDraftHost
global RapidDraftTimer
global RapidDraftPipeName

-- 各视图的 2D 投影：顶(x,y) / 前(x,z) / 左(y,z)
fn viewRect obj viewName = (
    local mn = obj.min
    local mx = obj.max
    case viewName of
    (
        "顶视图": #([mn.x, mn.y], [mx.x, mn.y], [mx.x, mx.y], [mn.x, mx.y])
        "前视图": #([mn.x, mn.z], [mx.x, mn.z], [mx.x, mx.z], [mn.x, mx.z])
        "左视图": #([mn.y, mn.z], [mx.y, mn.z], [mx.y, mx.z], [mn.y, mx.z])
    )
)

fn pointJson p = ( "[" + (p.x as string) + "," + (p.y as string) + "]" )

fn polylineJson objId viewName pts closed = (
    local s = "{\"objectId\":\"" + objId + "\",\"groupId\":\"\",\"view\":\"" + viewName + "\","
    s += "\"closed\":" + (if closed then "true" else "false") + ","
    s += "\"hiddenLine\":false,\"sectionBoundary\":false,\"sectionClip\":[],\"points\":["
    local first = true
    for p in pts do (
        if not first do s += ","
        s += pointJson p
        first = false
    )
    s += "],\"arcSpans\":[]}"
    s
)

fn extractDocument objs = (
    local views = #("顶视图", "前视图", "左视图")
    local polylines = #()
    local i = 0
    for obj in objs do (
        i += 1
        for v in views do (
            append polylines (polylineJson ("obj-" + (i as string)) v (viewRect obj v) true)
        )
    )
    local json = "{\"source\":\"3ds Max\",\"scenePath\":\"\",\"unit\":\"mm\","
    json += "\"colorPlanEnabled\":false,\"colorPlanAssets\":[],\"drawingObjects\":[],\"spaceBoxes\":[],\"polylines\":["
    local first = true
    for p in polylines do (
        if not first do json += ","
        json += p
        first = false
    )
    json += "]}"
    json
)

-- 管道轮询：收到 APPEND 请求 → 重新提取当前选择 → 回写
fn rapidDraftPollTick sender args = (
    try (
        if RapidDraftHost != undefined do (
            local req = RapidDraftHost.TakeRequest()
            if req != undefined and req != "" do (
                local json = extractDocument (selection as array)
                RapidDraftHost.SendResponse req json
            )
        )
    ) catch ()
)

fn rapidDraftStartBridge pipeName = (
    try (
        local bridgePath = (getDir #scripts) + "\\RapidDraft\\RapidDraft.Bridge.dll"
        if doesFileExist bridgePath do (
            dotNet.loadAssembly bridgePath
            RapidDraftHost = dotNetObject "RapidDraft.Bridge.PipeHost"
            RapidDraftHost.Start pipeName
            RapidDraftTimer = dotNetObject "System.Windows.Forms.Timer"
            RapidDraftTimer.Interval = 200
            dotNet.addEventHandler RapidDraftTimer "Tick" rapidDraftPollTick
            RapidDraftTimer.Start()
        )
    ) catch ()
)

fn rapidDraftStart = (
    local objs = selection as array
    if objs.count == 0 do (
        messageBox "请先在场景中选择要绘制的对象。" title:"RapidDraft"
        return()
    )
    local scriptDir = (getDir #scripts) + "\\RapidDraft\\"
    local jsonPath = scriptDir + "rapiddraft-scene.json"
    local json = extractDocument objs
    local f = createFile jsonPath
    if f == undefined do (
        messageBox "无法写入场景文件，请检查目录权限。" title:"RapidDraft"
        return()
    )
    format "%" json to:f
    close f

    local guid = (dotNetClass "System.Guid").NewGuid().ToString("N")
    RapidDraftPipeName = "rapiddraft-" + guid
    rapidDraftStartBridge RapidDraftPipeName

    local exePath = scriptDir + "RapidDraft.App.exe"
    if doesFileExist exePath do (
        local psi = dotNetObject "System.Diagnostics.ProcessStartInfo"
        psi.FileName = exePath
        psi.Arguments = "\"" + jsonPath + "\" --pipe " + RapidDraftPipeName
        psi.WorkingDirectory = scriptDir
        psi.UseShellExecute = false
        (dotNetClass "System.Diagnostics.Process").Start psi
    )
)

rapidDraftStart()
