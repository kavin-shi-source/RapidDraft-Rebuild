-- =====================================================================
-- RapidDraft.Main.ms — 3ds Max 侧入口（RapidDraft 施工图绘制系统 复刻版）
--
-- v6：Max 侧只负责「dump 原始网格」（顶点/面/面法线）到文本文件；
--     轮廓剪影提取改由 C#（RapidDraft.App.exe）完成，对标原版「C++ .dlu 提取」。
--     避免 MAXScript 解释执行在大网格下卡死。
-- =====================================================================

global RapidDraftHost
global RapidDraftTimer
global RapidDraftPipeName

-- 把选中对象 dump 成原始网格文本；返回文件路径，失败返回 undefined
fn dumpRawMesh = (
    local objs = selection as array
    if objs.count == 0 do ( return undefined )
    local activeViewType = viewport.getType()
    local scriptDir = (getDir #scripts) + "\\RapidDraft\\"
    local meshPath = (getDir #temp) + "\\rdmesh-" + ((dotNetClass "System.Guid").NewGuid()).ToString() + ".txt"
    local oneMm = units.decodeValue "1mm"
    if oneMm <= 0 do ( return undefined )
    local f = createFile meshPath
    if f == undefined do ( return undefined )

    format "%\n" objs.count to:f
    local oi = 0
    for obj in objs do (
        oi += 1
        local m = undefined
        try ( m = snapshotAsMesh obj ) catch ( m = undefined )
        if m == undefined then (
            format "empty\n0 0\n" to:f
            continue
        )
        local nv = m.numverts
        local nf = m.numfaces
        if nf == 0 then (
            format "empty\n0 0\n" to:f
            free m
            continue
        )
        format "obj-%\n" oi to:f
        format "% %\n" nv nf to:f
        for i = 1 to nv do (
            -- snapshotAsMesh returns evaluated world-state mesh; do not apply
            -- objectTransform a second time. Explicitly use the world reference.
            local p = (in coordsys world (getVert m i)) / oneMm
            format "% % %\n" p.x p.y p.z to:f
        )
        for i = 1 to nf do (
            local fc = getFace m i
            format "% % %\n" (fc.x as integer) (fc.y as integer) (fc.z as integer) to:f
        )
        for i = 1 to nf do (
            local nrm = getFaceNormal m i
            format "% % %\n" nrm.x nrm.y nrm.z to:f
        )
        free m
    )
    -- Optional trailer, read together with the mesh even on single-instance reload.
    format "RDVIEW %\n" activeViewType to:f
    close f
    meshPath
)

fn rapidDraftStart = (
    local objs = selection as array
    if objs.count == 0 do (
        messageBox "请先在场景中选择要绘制的对象。" title:"RapidDraft"
        return()
    )
    local meshPath = dumpRawMesh()
    if meshPath == undefined do (
        messageBox "无法写入网格文件，请检查目录权限。" title:"RapidDraft"
        return()
    )
    local scriptDir = (getDir #scripts) + "\\RapidDraft\\"
    local exePath = scriptDir + "RapidDraft.App.exe"
    if doesFileExist exePath do (
        local psi = dotNetObject "System.Diagnostics.ProcessStartInfo"
        psi.FileName = exePath
        psi.Arguments = "--mesh \"" + meshPath + "\""
        psi.WorkingDirectory = scriptDir
        psi.UseShellExecute = false
        (dotNetClass "System.Diagnostics.Process").Start psi
    )
)

rapidDraftStart()
