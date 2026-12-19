namespace Fishing;

public sealed partial class HarborHud
{
    const string Styles="""
.overlay, .hud { position:absolute; width:100%; height:100%; color:#e9f3f1; font-family:Inter; font-size:18px; pointer-events:none; }
.flash { position:absolute; width:100%; height:100%; background-color:#fffbe4; pointer-events:none; }
.badge, .shortcut, .guide { position:absolute; flex-direction:column; background-color:rgba(8,28,38,.9); border-radius:14px; padding:15px 22px; gap:6px; border:1px solid #42616b; }
.badge { top:32px; left:36px; border-left:4px solid #73dec6; }
.shortcut { top:32px; right:36px; align-items:flex-end; }
.watermark { position:absolute; left:36px; bottom:34px; flex-direction:column; gap:4px; background-color:rgba(8,28,38,.62); border-left:3px solid #efb767; border-radius:5px; padding:10px 15px; pointer-events:none; }
.watermarkTitle { font-size:18px; font-weight:700; color:#ffce88; }
.watermarkNote { font-size:16px; color:#e0eaeb; }
.title { color:#8cecd1; font-size:19px; font-weight:700; }
.num { font-size:20px; color:#fff5de; font-weight:600; }
.soft { font-size:17px; color:#bdd1d8; }
.dot { position:absolute; top:48%; left:49.8%; font-size:36px; color:white; text-shadow:1px 1px 4px black; }
.message { position:absolute; top:17%; left:30%; width:40%; text-align:center; background-color:#103f47; color:#ffdc90; border-radius:15px; padding:13px; font-size:21px; }
.guide { bottom:34px; width:548px; left:50%; margin-left:-274px; align-items:center; }
.meter,.stress { background-color:#365761; width:96%; height:6px; margin:4px; border-radius:3px; }
.stress { background-color:#482f35; }
.danger,.bar { height:100%; background-color:#64dec0; border-radius:3px; }
.hot { background-color:#ffb761; }
.danger { background-color:#ffba63; }
.warningBar { background-color:#ff5249; }
.warning { color:#ffbe76; font-weight:700; }
.shade { position:absolute; width:100%; height:100%; background-color:rgba(3,17,26,.64); align-items:center; justify-content:center; pointer-events:all; }
.card { width:1360px; max-width:96%; height:902px; max-height:94%; background-color:#0c202d; border:1px solid #426171; border-radius:24px; overflow:hidden; flex-direction:column; box-shadow:0 12px 56px rgba(2,12,22,.40); }
.top,.foot { flex-shrink:0; align-items:center; justify-content:space-between; padding:0 32px; background-color:#132f3c; }
.top { height:102px; gap:32px; border-bottom:1px solid #284858; }
.brand,.column { flex-direction:column; gap:4px; flex-grow:1; }
.big,.feature { font-size:32px; color:#fff7e8; font-weight:700; }
.overline { font-size:15px; font-weight:700; color:#77ddc4; letter-spacing:2px; }
.summary,.equipment,.toolbar,.actions,.between,.need,.rig { align-items:center; flex-shrink:0; gap:12px; }
.summary { gap:26px; }
.meta { font-size:18px; color:#c5d9e1; }
.muted,.group { color:#98b5c0; font-size:16px; }
.price { font-weight:700; color:#ffcc76; font-size:19px; }
.body { flex-grow:1; min-height:0; height:0; }
.nav { width:186px; flex-shrink:0; background-color:#102937; flex-direction:column; padding:10px 16px 18px 16px; overflow:scroll; }
.group { margin:9px 0 5px 16px; flex-shrink:0; font-size:15px; }
.btn,.accent,.trade,.warn,.tab,.selectednav { align-items:center; justify-content:center; cursor:pointer; padding:9px 16px; background-color:#294b5a; color:#e5f3f4; border-radius:9px; flex-shrink:0; font-weight:600; font-size:18px; }
.tab,.selectednav { height:45px; font-size:19px; justify-content:flex-start; background-color:transparent; padding-left:19px; color:#d2e4eb; }
.accent,.selectednav { background-color:#79e3c3; color:#073a39; font-weight:700; }
.trade { background-color:#ffcc75; color:#3b2809; }
.warn { background-color:#fb907c; color:#401c1a; }
.btn:hover,.tab:hover { background-color:#3c6475; color:white; }
.accent:hover,.selectednav:hover,.warn:hover,.trade:hover { background-color:#fff3d7; color:#18333b; }
.content { flex-direction:column; padding:24px 28px; gap:12px; overflow:scroll; flex-grow:1; flex-shrink:1; min-width:0; width:0; }
.head { color:#d6f5ee; font-weight:700; margin:8px 0; flex-shrink:0; font-size:22px; }
.explain,.copy,.caption { font-size:18px; color:#c3d8e0; flex-shrink:0; white-space:normal; }
.explain { margin:5px 0 10px 0; }
.help { gap:10px; }
.help .explain { margin:1px 0 3px 0; }
.row,.toolbar { padding:12px 15px; gap:10px; align-items:center; flex-wrap:wrap; background-color:#173444; border-radius:12px; flex-shrink:0; min-height:58px; }
.name { color:#f5e8c8; font-size:19px; min-width:136px; flex-shrink:0; }
.desc { color:#c3d7dd; font-size:17px; flex-grow:1; flex-shrink:1; white-space:normal; }
.field { color:white; width:282px; height:41px; background-color:#0b2331; border:1px solid #395b68; border-radius:8px; padding:6px 12px; pointer-events:all; }
.foot { min-height:52px; padding:12px 30px; }
.split { flex-shrink:0; gap:24px; width:100%; }
.main { flex-direction:column; width:60%; gap:12px; flex-shrink:0; }
.equipment { width:100%; }
.rig { width:48.9%; background-color:#173746; border:1px solid #2e5260; padding:14px 16px; height:88px; border-radius:14px; }
.between { justify-content:space-between; width:100%; }
.grid,.catalog { width:100%; flex-wrap:wrap; gap:10px; flex-shrink:0; }
.slot { width:18.5%; height:117px; flex-shrink:0; flex-direction:column; align-items:center; justify-content:center; border-radius:12px; border:2px solid #345360; background-color:#1b3949; cursor:pointer; }
.slot.empty { border:1px solid #233f4c; background-color:#112a38; cursor:default; }
.slot:hover { border-color:#a6cec9; background-color:#284d58; }
.slot.current { background-color:#1b4c50; border-color:#77ebc7; }
.slot.drag { border-color:#ffcd76; }
.slotIndex { position:absolute; top:6px; left:9px; font-size:14px; color:#88a9b8; pointer-events:none; }
.slotName { width:96%; font-size:16px; text-align:center; text-overflow:ellipsis; overflow:hidden; white-space:nowrap; pointer-events:none; }
.icon,.rowIcon,.smallIcon,.heroIcon,.shopIcon { flex-shrink:0; pointer-events:none; }
.icon { width:76px; height:76px; }
.smallIcon { width:32px; height:32px; }
.rowIcon { width:48px; height:48px; }
.heroIcon { width:184px; height:184px; }
.shopIcon { width:110px; height:110px; }
.detail,.offer { background-color:#173544; border-radius:16px; border:1px solid #2d4d5d; flex-direction:column; padding:22px; flex-shrink:0; gap:14px; }
.detail { flex-grow:1; width:0; min-height:624px; }
.visual { flex-shrink:0; width:100%; height:208px; align-items:center; justify-content:center; background-color:#102b3a; border-radius:13px; }
.copy { margin-bottom:5px; }
.actions { flex-wrap:wrap; gap:10px; }
.tileName { font-size:20px; font-weight:700; color:#faf2df; white-space:normal; }
.offer { width:24%; min-height:303px; padding:16px; align-items:center; gap:8px; }
.caption { text-align:center; font-size:16px; flex-grow:1; }
.tier { font-size:17px; font-weight:700; }
.rank1 { color:#e2e9ea; }
.rank2,.enough { color:#84e6b4; }
.rank3 { color:#80ccff; }
.rank4 { color:#d5a3ff; }
.rank5 { color:#ffce76; }
.rank6 { color:#ff99b9; }
.lacking { color:#ffab8d; }
.materials { flex-grow:1; min-width:250px; width:0; gap:8px; flex-wrap:wrap; }
.need { gap:5px; padding:3px 8px; background-color:#0e2734; border-radius:7px; font-size:16px; }
.hide { display:none; }
""";
}
