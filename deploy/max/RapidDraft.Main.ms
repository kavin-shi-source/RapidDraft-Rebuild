-- =====================================================================
-- RapidDraft.Main.ms — 3ds Max 侧入口（RapidDraft 施工图绘制系统 复刻版）
--
-- 职责：提取选中对象轮廓 → 写 ContourDocument JSON → 启动 WPF 宿主 → 托管管道。
-- 用法：由宏 RapidDraft-RapidDraft.mcr 的 fileIn 调用；也可在 Max 监听器直接 fileIn。
--
-- v2：轮廓提取改为「mesh 剪影」——对每个视图取 front/back 邻接面的分界边（剪影边），
--     输出真实外形轮廓（每边为一段 2 点折线）。比 v1 的包围盒矩形更接近真实轮廓。
--
-- ⚠ 本文件由代码生成，未经 3ds Max 运行校验，首次使用请按 README 步骤验证。
-- =====================================================================

global RapidDraftHost
global RapidDraftTimer
global RapidDraftPipeName

-- 该视图下「面向相机」的法线方向判定
fn isFrontFace normal viewName = (
    case viewName of
    (
        "顶视图": normal.z > 0.0
        "前视图": normal.y > 0.0
        "左视图": normal.x < 0.0
        default: true
    )
)

-- 该视图的 2D 投影
fn project2D p viewName = (
    case viewName of
    (
        "顶视图": [p.x, p.y]
        "前视图": [p.x, p.z]
        "左视图": [p.y, p.z]
        default: [p.x, p.y]
    )
)

-- 提取某视图的剪影边：front/back 分界边（每边为 #([x1,y1],[x2,y2])）
fn silhouetteEdges obj viewName = (
    local result = #()
    local m = undefined
    try ( m = snapshotAsMesh obj ) catch ( return #() )
    if m == undefined do return #()
    local nf = getNumFaces m
    if nf == 0 do ( free m; return #() )

    local total = dotNetObject "System.Collections.Generic.Dictionary`2[System.String,System.Int32]"
    local front = dotNetObject "System.Collections.Generic.Dictionary`2[System.String,System.Int32]"

    for f = 1 to nf do (
        local verts = getFace m f
        local nrm = getFaceNormal m f
        local fFront = isFrontFace nrm viewName
        local vs = #(verts.x as integer, verts.y as integer, verts.z as integer)
        for k = 1 to 3 do (
            local i1 = vs[k]
            local i2 = vs[(if k < 3 then (k + 1) else 1)]
            local key = if i1 < i2 then ((i1 as string) + "_" + (i2 as string)) else ((i2 as string) + "_" + (i1 as string))
            if total.ContainsKey key then ( total.Item[key] = total.Item[key] + 1 ) else ( total.Add key 1 )
            if fFront do (
                if front.ContainsKey key then ( front.Item[key] = front.Item[key] + 1 ) else ( front.Add key 1 )
            )
        )
    )

    local en = total.Keys.GetEnumerator()
    while en.MoveNext() do (
        local key = en.Current
        local t = total.Item[key]
        local fc = if front.ContainsKey key then front.Item[key] else 0
        -- 剪影：边界边（只被 1 个面使用）或 front/back 分界边（2 面 1 front 1 back）
        if t == 1 or (t == 2 and fc == 1) do (
            local parts = filterString key "_"
            local i1 = parts[1] as integer
            local i2 = parts[2] as integer
            local q1 = project2D (getVert m i1) viewName
            local q2 = project2D (getVert m i2) viewName
            append result #(q1, q2)
        )
    )
    free m
    result
)

fn pointJson p = ( "[" + (p.x as string) + "," + (p.y as string) + "]" )

fn polylineJson objId viewName pts closed hidden = (
    local s = "{\"objectId\":\"" + objId + "\",\"groupId\":\"\",\"view\":\"" + viewName + "\","
    s += "\"closed\":" + (if closed then "true" else "false") + ","
    s += "\"hiddenLine\":" + (if hidden then "true" else "false") + ","
    s += "\"sectionBoundary\":false,\"sectionClip\":[],\"points\":["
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
            local edges = silhouetteEdges obj v
            for e in edges do (
                append polylines (polylineJson ("obj-" + (i as string)) v e false false)
            )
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
