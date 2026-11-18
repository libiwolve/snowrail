export const review = {
  status: 'passed',
  checks: [
    {
      name: '六类地标的 Blender 近景、总览与背面审查',
      status: 'passed',
      evidence: '../event-landmarks/validation/{Camp,Tower,Ruins,Chapel,Depot,Beacon}_detail.png；../event-landmarks/Landmarks_Overview.png；Landmarks_Reverse.png。已修复教堂侧窗与扶壁重叠、钟楼雪帽朝向、帐篷重复材质和补给站底座深度。',
    },
    {
      name: '六类 GLB 文件结构、坐标、尺寸与材质名称',
      status: 'passed',
      evidence: '../event-landmarks/validation/glb-validation.json：六类通过；无相机、灯光、EXT_mesh_gpu_instancing；宽度与保守深度约束通过。',
    },
    {
      name: '实际加载、四视图、材质面板与场景结构检查',
      status: 'passed',
      evidence: '../event-landmarks/validation/Preview_ContactSheet.png；asset.getMaterials() 返回 60 个材质，营地材质卡名称正确；badNames=[]，sceneLint()=[]；framingReport ok=true，pivot=[0.01,0.61,-0.05]。',
    },
    {
      name: '材质、参数、撤销重做与保存恢复',
      status: 'passed',
      evidence: '../event-landmarks/validation/preview-verification.json：帐篷 3 个引用同步改色，撤销与重做恢复正确；积雪颜色、陈列间距和时辰均实际生效；间距 1.04 重载保留，恢复 1 后再次重载正确，最终 overrides=[]。',
    },
    {
      name: '24 秒连续导览的实际播放与关键帧检查',
      status: 'passed',
      evidence: '../event-landmarks/validation/Preview_Tour_{06s,12s,18s}.png：实际播放并观察到循环；暂停后时间保持不变；运行场景与编辑场景为独立实例；6／12／18 秒视角未见穿模或异常跳变。',
    },
    {
      name: '独立 Unity 2022.3 / URP 14 导入与 prefab 验收',
      status: 'passed',
      evidence: '../event-landmarks/validation/unity-import-report.json：六类 passed=true，材质空槽 0，轴向、尺寸、接地通过；未保存共享场景、未修改事件逻辑。',
    },
  ],
  limitations: [
    '本次内容验收使用 offscreen-validation，未将其视为桌面原生工具栏或 IPC 的验收。',
    '独立 Unity 工程验收不等于已接入 ExpeditionDiorama；节点上的最终遮挡和镜头比例仍需接入后检查。',
  ],
}
