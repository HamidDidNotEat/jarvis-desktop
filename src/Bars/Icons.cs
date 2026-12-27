namespace JarvisDesktop.Bars;

/// <summary>The icon family of the window, made by tools\icons.mjs from ui\shared\icons.js. Do not change it here.</summary>
static class Icons
{
    /// <summary>On a grid of 24, line width 1.7, round ends. p = path, f = filled path, c = circle, d = filled dot, r = rectangle with round corners.</summary>
    public static readonly Dictionary<string, string> All = """
        file|p M6.5 3.5h7l4.5 4.5v12.5H6.5zM13.5 3.5V8H18
        bolt|p M13 3.5L5.5 13.5H11L10.5 20.5 18.5 10H13z
        smile|c 12 12 8.3;d 9.2 10 1.1;d 14.8 10 1.1;p M8.3 14.2a4.3 4.3 0 0 0 7.4 0
        gear|c 12 12 3;p M12 3.8v2.7M12 17.5v2.7M3.8 12h2.7M17.5 12h2.7M6.2 6.2l1.9 1.9M15.9 15.9l1.9 1.9M17.8 6.2l-1.9 1.9M8.1 15.9l-1.9 1.9
        sliders|p M4 7h8.5M17.5 7H20M4 12h2.5M11.5 12H20M4 17h10.5M19.5 17h.5;c 15 7 2.3;c 9 12 2.3;c 17 17 2.3
        search|c 10.8 10.8 6.3;p M15.5 15.5L20 20
        bell|p M6.2 16.5V11a5.8 5.8 0 0 1 11.6 0v5.5l1.4 1.8H4.8zM10.2 21h3.6
        wifi|p M3.5 9.8a12.2 12.2 0 0 1 17 0M6.6 13a7.8 7.8 0 0 1 10.8 0M9.6 16.1a3.5 3.5 0 0 1 4.8 0;d 12 19 1.2
        volume|p M4 10v4h3.3l4.5 3.8V6.2L7.3 10zM15.5 9.3a3.9 3.9 0 0 1 0 5.4M18 6.8a7.6 7.6 0 0 1 0 10.4
        power|p M12 3.5v8M7.2 6.7a7.4 7.4 0 1 0 9.6 0
        cpu|r 7 7 10 10 2;p M10 3.8V7M14 3.8V7M10 17v3.2M14 17v3.2M3.8 10H7M3.8 14H7M17 10h3.2M17 14h3.2
        memory|r 3.5 7 17 8.5 1.5;p M7.5 9.8v3M12 9.8v3M16.5 9.8v3M6.5 15.5V18M10.2 15.5V18M13.8 15.5V18M17.5 15.5V18
        card|r 3.5 6.5 17 9.5 1.5;c 9 11.25 2.4;c 15.3 11.25 2.4;p M3.5 19h8
        palette|p M12 3.5a8.5 8.5 0 1 0 0 17c1.7 0 2.1-1.1 1.7-2.3-.5-1.4.5-2.7 2-2.7h1.8a3 3 0 0 0 3-3c0-5-3.8-9-8.5-9z;d 8 10.2 1.1;d 12 7.6 1.1;d 16 10.2 1.1
        bar|r 3.5 4.5 17 15 2;p M8 4.5v2.3a1.4 1.4 0 0 0 1.4 1.4h5.2A1.4 1.4 0 0 0 16 6.8V4.5
        dock|r 3.5 4.5 17 15 2;r 7.5 13.6 9 3.2 1.2
        launcher|d 6 6 1.5;d 12 6 1.5;d 18 6 1.5;d 6 12 1.5;d 12 12 1.5;d 18 12 1.5;d 6 18 1.5;d 12 18 1.5;d 18 18 1.5
        window|r 3.5 5 17 14 2;p M3.5 9.3h17
        motion|p M3.5 17.5c6 0 5-10.5 11-10.5h5.5M16.8 3.8L20 7l-3.2 3.2
        image|r 3.5 4.5 17 15 2;c 8.8 9.3 1.6;p M4 17.3l5-4.6 3.6 3.2 3-2.6 4.7 4.2
        canvas|p M4 8.5V4h4.5M20 8.5V4h-4.5M4 15.5V20h4.5M20 15.5V20h-4.5;r 8.8 9.3 6.4 5.4 1.2
        gauge|p M5.2 18a8.5 8.5 0 1 1 13.6 0M12.9 13.2l3.3-4.4;c 12 14.3 1.4
        undo|p M8.3 5L4.3 9l4 4M4.5 9H14a5.5 5.5 0 0 1 0 11H9.5
        check|p M5 12.7l4.4 4.3L19 7.3
        right|p M9.5 6l6 6-6 6
        left|p M14.5 6l-6 6 6 6
        down|p M6 9.5l6 6 6-6
        up|p M6 14.5l6-6 6 6
        close|p M6 6l12 12M18 6L6 18
        minimize|p M5.5 12h13
        maximize|r 6 6 12 12 1.5
        restore|r 5 8.5 10.5 10.5 1.5;p M8.5 8.5V6.5A1.5 1.5 0 0 1 10 5h7.5A1.5 1.5 0 0 1 19 6.5V14a1.5 1.5 0 0 1-1.5 1.5h-2
        plus|p M12 5v14M5 12h14
        minus|p M5 12h14
        refresh|p M19.5 12a7.5 7.5 0 1 1-2.2-5.3M19.5 3.8v4.5H15
        folder|p M3.5 18.5v-13h6l2 2.5h9v10.5z
        terminal|p M5 7l5 5-5 5M12.5 17H19
        play|f M8 5.5v13l11-6.5z
        monitor|r 3.5 4.5 17 11.5 2;p M9 20h6M12 16v4
        moon|p M19.5 14.3A8 8 0 1 1 9.7 4.5a6.4 6.4 0 0 0 9.8 9.8z
        info|c 12 12 8.3;p M12 11.2v5M12 7.8v.1
        clock|c 12 12 8.3;p M12 7.5V12l3 2
        drop|p M12 3.5s6.3 6.7 6.3 11a6.3 6.3 0 0 1-12.6 0c0-4.3 6.3-11 6.3-11z
        box|p M12 3.5l7.8 4.4v8.2L12 20.5l-7.8-4.4V7.9zM4.2 7.9L12 12.3l7.8-4.4M12 12.3v8.2
        corner|p M4.5 19.5V12A7.5 7.5 0 0 1 12 4.5h7.5
        bluetooth|p M7 7.8l10 8.4-5 4.3v-17l5 4.3-10 8.4
        more|d 6 12 1.5;d 12 12 1.5;d 18 12 1.5
        mute|p M4 10v4h3.3l4.5 3.8V6.2L7.3 10zM15.8 9.7l4.6 4.6M20.4 9.7l-4.6 4.6
        quiet|p M4 10v4h3.3l4.5 3.8V6.2L7.3 10zM15.5 9.3a3.9 3.9 0 0 1 0 5.4
        cable|r 4 4.5 16 12.5 2.5;p M8.5 17v3h7v-3M8.5 4.5v3.3M12 4.5v3.3M15.5 4.5v3.3
        offline|p M4.5 4.5l15 15M3.5 9.8a12.2 12.2 0 0 1 4-2.6M11.5 6.3a12.2 12.2 0 0 1 9 3.5M6.6 13a7.8 7.8 0 0 1 3.3-2M14.8 11.3a7.8 7.8 0 0 1 2.6 1.7;d 12 19 1.2
        pause|f M7.5 5.5h3v13h-3zM13.5 5.5h3v13h-3z
        lock|r 5.5 10.5 13 9.5 2;p M8.5 10.5V8a3.5 3.5 0 0 1 7 0v2.5
        leave|p M13.5 4.5H6.5A1.5 1.5 0 0 0 5 6v12a1.5 1.5 0 0 0 1.5 1.5h7M10.5 12H20M16.5 8.5L20 12l-3.5 3.5
        """.Split('\n').Select(l => l.Trim().Split('|')).ToDictionary(l => l[0], l => l[1]);
}
