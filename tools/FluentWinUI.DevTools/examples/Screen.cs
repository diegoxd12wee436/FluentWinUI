using FluentWinUI.Core;
using static FluentWinUI.Core.Fluent;

public static class Preview
{
    public static FluentElement Build() =>
        VStack(gap: 16,
            Text("ORBITAL / CONTROL", size: 15, color: ThemeColor.Muted),
            Text("Signal overview", size: 32, weight: TextWeight.Bold),
            HStack(gap: 16,
                Card().Grow().Pad(20).Child(VStack(gap: 12,
                    Text("UPLINK", size: 13, color: ThemeColor.Muted),
                    Text("98.4%", size: 40, weight: TextWeight.Bold),
                    Chart(62, 74, 58, 88, 92, 98).Bars().Height(110))),
                Card().Grow().Pad(20).Child(VStack(gap: 12,
                    Text("POWER", size: 13, color: ThemeColor.Muted),
                    Text("72 kW", size: 40, weight: TextWeight.Bold),
                    Chart(58, 66, 79, 72, 85, 72).Line().Height(110)))),
            Button("Acknowledge").Accent().Height(44))
            .Pad(30);
}
