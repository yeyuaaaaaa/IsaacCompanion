using System;

internal static class FloorNameHelper
{
    static readonly string[,] MainChapters = {
        { "地下室", "地窖", "燃烧地下室" },
        { "洞穴", "地下墓穴", "水淹洞穴" },
        { "深牢", "墓穴", "阴湿深牢" },
        { "子宫", "血宫", "伤痕子宫" }
    };
    static readonly string[,] AlternateChapters = {
        { "下水道", "污水井" }, { "矿洞", "灰坑" }, { "陵墓", "炼狱" }, { "尸宫", "尸宫" }
    };
    static readonly string[] GreedFloors = { "地下室", "洞穴", "深牢", "子宫", "阴间", "商店", "超贪婪王" };

    public static string Describe(RunState run, RoomSnapshot room, bool showNumber)
    {
        int stage = run.Stage, type = run.StageType, number = stage;
        // ROOM carries GetStage; RUN carries GetAbsoluteStage. These differ in Greed.
        bool currentRoom = room != null && room.HasLocation && room.StageType == type &&
            (run.IsGreed ? room.Stage * 2 - 1 == stage || room.Stage == stage : room.Stage == stage);
        string name = null;
        if (run.IsGreed)
        {
            number = currentRoom ? room.Stage : stage > 0 && stage % 2 == 1 ? (stage + 1) / 2 : 0;
            if (number >= 1 && number <= GreedFloors.Length) name = GreedFloors[number - 1];
            else number = stage;
        }
        else if (stage >= 1 && stage <= 8)
        {
            int chapter = (stage - 1) / 2;
            if (type >= 0 && type <= 2) name = MainChapters[chapter, type];
            if (type == 4 || type == 5) name = AlternateChapters[chapter, type - 4];
            if (name != null) name += RunFloorProgress.IsXL(run) ? " XL" : stage % 2 == 1 ? " I" : " II";
        }
        else
        {
            switch (stage)
            {
                case 9: name = "蓝子宫"; break;
                case 10: name = type == 0 ? "阴间" : type == 1 ? "大教堂" : null; break;
                case 11: name = type == 0 ? "黑暗层" : type == 1 ? "宝箱层" : null; break;
                case 12: name = "虚空"; break;
                case 13: name = "家"; break;
            }
        }
        string ordinal = number > 0 ? "第 " + number + " 层" : "楼层未知";
        if (name == null) return ordinal;
        if (!run.IsGreed && currentRoom && room.Phase == 2 && stage < 13) name = "返程 · " + name;
        return showNumber ? name + "（" + ordinal + "）" : name;
    }

    public static string Status(RunState run, RoomSnapshot room, bool showNumber)
    {
        return Describe(run, room, showNumber) + " · " + RunState.Clock(run.Seconds) + " · " + run.Display + "(" + run.Mode + ")";
    }
}
