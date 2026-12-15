using Godot;
using System;

public partial class Hub
{
    const int PartsX = 746;
    static readonly string[] ViewNames = { "전신", "무장", "후면", "상반신" };
    static readonly string[] PilotNames = { "세린  ·  수줍음", "레나  ·  당당함", "유나  ·  장난기" };

    void ViewControls()
    {
        void Arrow(int x, int direction, string hint)
        {
            var b = Wing.At(ui, new(x,828,58,52), "", () => StepView(direction));
            b.TooltipText = hint;
            b.Draw += () =>
            {
                var origin = b.Size/2;
                b.DrawPolyline(new Vector2[] { origin+new Vector2(-3*direction,-7), origin+new Vector2(4*direction,0),
                    origin+new Vector2(-3*direction,7) }, Wing.Mint, 2, true);
            };
        }
        Arrow(635,-1,slot < 0 ? "이전 분류  [Q]" : "이전 부위  [Q]");
        Arrow(907, 1,slot < 0 ? "다음 분류  [E]" : "다음 부위  [E]");
        Wing.At(ui, new(1084,828,174,52), "정면 보기", () => Overview(true));
        var pilot = Wing.At(ui, new(432,828,154,52), PilotNames[pose.Pilot], () =>
        {
            Main.S.PilotStyle = (pose.Pilot + 1) % PilotNames.Length;
            Accent(BayAction.Pilot);
            Changed();
        });
        pilot.TooltipText = "파일럿 변경  ·  코어, 확장 기능, 후면 장갑에서 반응 확인";
        if (slot < 0 || slot == 3)
        {
            var guard = Wing.At(ui, new(PartsX+(slot < 0 ? 252 : 160),146,slot < 0 ? 126 : 104,50),
                rearGuard ? "다리 보기" : "후면 장갑", () => SelectSlot(3,false,!rearGuard));
            Wing.ListStyle(guard,rearGuard);
        }
    }

    // Show the new choice immediately. Fade in its rows in reading order
    // without moving the hit targets or replaying on unrelated refreshes.
    void RevealRows(Control list)
    {
        if (view.Progress > .12f) return;
        int index = 0;
        foreach (var child in list.GetChildren())
        {
            if (child is not Control row || index == 5) continue;
            row.Modulate = new Color(1,1,1,.22f);
            row.CreateTween().TweenProperty(row,"modulate:a",1,.16).SetDelay(index++*.026)
                .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        }
    }

    void PaintInspection(WingCanvas c)
    {
        string name = rearGuard ? "후면 장갑" : slot < 0 ? ViewNames[group] : Db.SlotNames[slot];
        Wing.Label(c, slot < 0 ? "기체 정비" : rearGuard ? "후면 장갑" : name+" 교체", PartsX, 193, slot < 0 ? 40 : rearGuard ? 30 : 33, Wing.Text);
        Wing.Label(c, "Q", 600, 861, 16, Wing.Dim, 35, Wing.Mid);
        Wing.Label(c, "E", 965, 861, 16, Wing.Dim, 35, Wing.Mid);
        Wing.Label(c, name, 694, 861, 18, Wing.Text, 125, Wing.Mid);
        Wing.Label(c, $"{view.Magnification:0.0}×", 819, 861, 18, Wing.Mint, 74, Wing.Mid);
        c.DrawLine(new(817,844),new(817,864),Wing.Rule);

        // Move the focus guides out to the edges to keep the pilot's face clear.
        if (slot >= 0 || view.Manual)
        {
            for (int i = -1; i <= 1; i+=2)
            for (int j = -1; j <= 1; j+=2)
            {
                float open = 1-Mathf.SmoothStep(.12f,.86f,view.Progress);
                Vector2 corner = InspectionArea.GetCenter()+new Vector2(i*(318+16*open),j*(314+18*open));
                c.DrawPolyline(new Vector2[]{corner-new Vector2(22*i,0),corner,corner-new Vector2(0,22*j)},
                    Wing.Mint with { A = .64f }, 1.5f);
            }
        }
        if (hoverTime <= 0 || hoverSlot < 0 || view.Moving || dragging) return;
        var p = ui.GetLocalMousePosition();
        float sign = p.X < InspectionArea.GetCenter().X ? 1 : -1;
        float dy = p.Y < 166 ? 39 : -39;
        Vector2 elbow = p + new Vector2(40*sign,dy);
        Vector2 end = elbow + new Vector2(112*sign,0);
        c.DrawArc(p, 11, 0, Mathf.Tau, 32, Wing.Mint, 1.5f, true);
        c.DrawPolyline(new[] { p, elbow, end }, Wing.Mint, 1.5f, true);
        float x = Mathf.Min(elbow.X,end.X);
        c.DrawRect(new Rect2(x, end.Y-32,112,31),new Color("08141bea"));
        Wing.Label(c, Db.SlotNames[hoverSlot], x,end.Y-10,16,Wing.Mint,112,Wing.Mid);
    }

    void ExtractionStatus()
    {
        var save = Main.S;
        int protectedSlot = save.SafeSlot;
        int kits = 2 + Math.Min(save.KitCarry, save.StashGrid.Count(Items.Kit));
        var equipment = Wing.At(ui, new(PartsX,687,182,88),"", () => SelectSlot(protectedSlot));
        Wing.ListStyle(equipment,false,true);
        equipment.Draw += () => Wing.Mark(equipment,"lock",15,16,18,Wing.Gold);
        Line(equipment,"안전 소켓",42,10,15,Wing.Dim);
        Line(equipment,Db.SlotNames[protectedSlot],15,40,19,Wing.Gold);
        equipment.TooltipText = "귀환 실패 시 보존  ·  " + Items.Name(save.Equip[protectedSlot]);
        var supplies = Wing.At(ui,new(PartsX+190,687,187,88),"", () => Navigate(4));
        Wing.ListStyle(supplies,false,true);
        supplies.Draw += () => Wing.Mark(supplies,"repair",14,15,18,Wing.Mint);
        Line(supplies,"수리 키트",42,9,15,Wing.Dim);
        Line(supplies,kits+"개",110,7,18,Wing.Text,true,15);
        Line(supplies,"출격 보험",15,47,15,Wing.Dim);
        Line(supplies,save.Insured ? "ON" : "OFF",94,44,18,save.Insured ? Wing.Mint : Wing.Dim,true,15);
        supplies.TooltipText = "출격 준비에서 키트와 보험 설정";
    }
}
