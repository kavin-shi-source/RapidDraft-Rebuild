-- =====================================================================
-- RapidDraft.Main.ms — 3ds Max 侧入口（RapidDraft 施工图绘制系统 复刻版）
--
-- 职责：提取选中对象轮廓 → 写 ContourDocument JSON → 启动 WPF 宿主 → 托管管道。
-- 用法：由宏 RapidDraft-RapidDraft.mcr 的 fileIn 调用；也可在 Max 监听器直接 fileIn。
--
-- v5：剪影提取用「零填充字符串键 + 原生 sort」做边计数（O(n log n)，纯 MAXScript）。
--     3ds Max 2027 的 dotNet 为 .NET Core，.NET 集合的索引器在 MAXScript 里类型不匹配，
--     故完全避开 .NET 集合。
-- =====================================================================

global RapidDraftHost
global RapidDraftTimer
global RapidDraftPipeName

-- 该视图下「面向相机」的法线方向判定
fn isFrontFace normal viewName = (
    local r = true
    if viewName == "顶视图" do ( r = normal.z > 0.0 )
    if viewName == "前视图" do ( r = normal.y > 0.0 )
    if viewName == "左视图" do ( r = normal.x < 0.0 )
    r
)

-- 该视图的 2D 投影
fn project2D p viewName = (
    if viewName == "前视图" do ( return [p.x, p.z] )
    if viewName == "左视图" do ( return [p.y, p.z] )
    [p.x, p.y]
)

-- 提取某视图的剪影边：front/back 分界边（每边为 #([x1,y1],[x2,y2])）
fn silhouetteEdges obj viewName = (
    local result = #()
    local m = undefined
    try ( m = snapshotAsMesh obj ) catch ( return #() )
    if m == undefined do return #()
    local nf = getNumFaces m
    if nf == 0 do ( free m; return #() )

    -- 纯 MAXScript 排序法：零填充字符串键 + 原生 sort（O(n log n)），避开 .NET 集合在 .NET Core 下的类型匹配问题
    local edges = #()
    for f = 1 to nf do (
        local verts = getFace m f
        local nrm = getFaceNormal m f
        local fFront = isFrontFace nrm viewName

        local v1 = verts.x as integer
        local v2 = verts.y as integer
        local v3 = verts.z as integer

        -- 三条边：(v1,v2) (v2,v3) (v3,v1)
        for k = 1 to 3 do (
            local a = v1
            local b = v2
            if k == 2 do ( a = v2; b = v3 )
            if k == 3 do ( a = v3; b = v1 )

            local lo = a
            local hi = b
            if a > b do ( lo = b; hi = a )

            local los = lo as string
            local his = hi as string
            while los.count < 8 do ( los = "0" + los )
            while his.count < 8 do ( his = "0" + his )
            local key = los + "_" + his + "_"
            if fFront do ( key = key + "F" )
            if not fFront do ( key = key + "B" )
            append edges key
        )
    )

    sort edges

    local i = 1
    while i <= edges.count do (
        local parts = filterString edges[i] "_"
        local loStr = parts[1]
        local hiStr = parts[2]
        local totalCount = 0
        local frontCount = 0
        while i <= edges.count do (
            local parts2 = filterString edges[i] "_"
            if parts2[1] != loStr or parts2[2] != hiStr do ( exit )
            totalCount += 1
            if parts2[3] == "F" do ( frontCount += 1 )
            i += 1
        )
        if totalCount == 1 or (totalCount == 2 and frontCount == 1) do (
            local vi1 = loStr as integer
            local vi2 = hiStr as integer
            local q1 = project2D (getVert m vi1) viewName
            local q2 = project2D (getVert m vi2) viewName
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

    local rnd = random 100000000 999999999
    RapidDraftPipeName = "rapiddraft-" + (rnd as string)
    -- v3.1：桥接暂时关闭。原因：RapidDraft.Bridge.dll 是 .NET 8，而 3ds Max 的 dotNet
    -- 是 .NET Framework，dotNet.loadAssembly 加载 .NET 8 程序集可能阻塞，导致窗口迟迟不出。
    -- 先保证绘图窗口可靠弹出；「追加选择」桥接后续用 .NET Framework 版重新编译后再开。
    -- rapidDraftStartBridge RapidDraftPipeName

    local exePath = scriptDir + "RapidDraft.App.exe"
    if doesFileExist exePath do (
        local psi = dotNetObject "System.Diagnostics.ProcessStartInfo"
        psi.FileName = exePath
        psi.Arguments = "\"" + jsonPath + "\""
        psi.WorkingDirectory = scriptDir
        psi.UseShellExecute = false
        (dotNetClass "System.Diagnostics.Process").Start psi
    )
)

rapidDraftStart()
