# WinKnotch UI preferences

- All buttons placed next to other buttons must use dock-style group magnification: the hovered button grows most, immediate neighbors grow less, and the group returns smoothly on exit.
- Use the shared Control button factory and MagnifyButtonGroup behavior, including for new screens. Preserve the dock's own magnification.
- Reserve space or limit scaling so magnified buttons never overlap or clip. Honor the animation-speed setting.
- Exception: tab-bar buttons do not magnify. Use a translucent glass tab bar and sliding selection highlight instead.
- New media content must center itself in its available area as content changes. Preserve the user's island placement. Keep the entire battery badge inside the collapsed outline, including side docks.
- Size the collapsed clock and expanded media from measured content before clipping the shell. The clock and battery form a centered row with a fixed gap; do not trim padding by shrinking below their combined bounds.
- Keep the collapsed clock's anchor fixed. Position the battery independently with at least 22 units of inset from the outer edge; do not move or shrink the clock to balance the badge. This supersedes the earlier shared-row layout preference.
- File Shelf and Clipboard must use content-driven width and measured height: compact when empty, grow with rows, cap the list viewport and scroll beyond it, and shrink again when cleared. Keep footer space in the measurement.
- Tab bar matches the island's length and supports persistent drag reordering without hover magnification.
- Battery and Notes split out to the right through an hourglass neck, inherit expanded contents, and merge back into the parent on collapse. Do not leave separate collapsed mini-islands or require hovering to expand them.
- Split panes match the original island's height and length. Their shell must emerge from the right edge, hold a sticky neck, release using the existing edge-detachment recoil, and scroll long content inside rather than growing taller.
- Tabs show an icon above a small text label at all sizes. During side splits, deform the parent's actual right edge and grow the child from that edge; do not use a popup fade as the emergence animation.
- Side-split animation uses one shared shell surface for parent, neck, and daughter until separation. Do not return to independently scaled popup windows plus a connector. Inspect frame captures when changing the motion.
- Buttons that open secondary islands are toggles: clicking the same launcher again closes its existing island, using the return animation where supported.
