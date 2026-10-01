# Presentation uses uGUI and TextMeshPro

The game's screens and cards are built with uGUI (Canvas, scaled from a 1920×1080 reference) and TextMeshPro. We chose it over UI Toolkit, whose runtime support for moving and animating cards is less mature and which cannot use our TMP font assets directly, and over world-space sprites with a uGUI overlay, which would split the UI across two systems and make the later mobile layout harder. The project already references uGUI and TMP and generates TMP font assets for Orbitron and Rajdhani.
