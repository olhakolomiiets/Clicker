# Общие материалы URP

Два ресурса: MAT_SP_Plants_Opaque и MAT_SP_Plants_Glass, Shader Universal Render Pipeline/Lit, Metallic workflow. Enable GPU Instancing = On. Фактический instancing не проверялся в Unity.

| Карта 256×256 | Цветовое пространство | Каналы |
|---|---|---|
| T_SP_Plants_BaseColor.png | sRGB | RGB — BaseColor, A — прозрачность стекла |
| T_SP_Plants_MetallicSmoothness.png | Linear, sRGB Off | R — Metallic; A — Smoothness; G — вспомогательный Blender Specular IOR; B = 0 |
| T_SP_Plants_Emission.png | sRGB | RGB — нормализованный emission, умножить на 3.5 |

Base Map tint = white (1,1,1,1). Metallic map назначить в Metallic, Smoothness Source = Metallic Alpha, Metallic/Smoothness multipliers = 1. Emission включён; карта Emission × linear RGB (3.5,3.5,3.5). Чёрные ячейки не светятся. URP Lit не использует G вспомогательного канала: стандартный диэлектрический блик может отличаться от Blender. Normal/detail/occlusion maps не требуются; прозрачность стекла не управляется альфа-каналом MetallicSmoothness.

Opaque: Surface Opaque, Render Face Front (Cull Back), Alpha Clipping Off, ZWrite On, Queue 2000, ShadowCaster On, Receive Shadows On.

Glass: Surface Transparent, Blending Alpha, Preserve Specular Off, Render Face Front (Cull Back), Alpha Clipping Off, ZWrite Off, Queue 3000, ShadowCaster Off, Receive Shadows Off. Стекло использует ту же Base Map, её A и лёгкий цветовой оттенок. Без преломления, шума и процедурной мутности. Не повышать непрозрачность tint-ом; исходные значения закодированы в A. Прозрачные оболочки отделены от непрозрачных внутренностей.

Настройки всех трёх текстур: Default, Max Size 256, Wrap Clamp, Filter Point, Aniso 1, Mip Maps Off, Compression None, Read/Write Off, Alpha Source Input, Alpha Is Transparency Off. Последняя настройка важна для сохранения независимых каналов. Для каждой грани UV постоянен и попадает в центр 16×16 px ячейки. Семь пикселей запаса до границы ячейки. 92 заполненные ячейки в сетке 16×16; все файлы используют одну раскладку.

Три RGBA8 карты занимают 768 KiB без mipmaps на уровне несжатых пикселей, без учёта служебных накладных расходов. Потери компрессии не включены, чтобы сохранить палитру и альфа-каналы. При будущей платформенной компрессии проверять стекло и цветовые границы на целевом устройстве.

SteamPunkPlants_Shared.blend содержит общую Blender-библиотеку. Это вспомогательный авторский ресурс; не импортировать его в Unity вместо двух .mat. Финальные BLEND также содержат упакованные копии трёх текстур.

URP Lit: https://docs.unity3d.com/6000.0/Documentation/Manual/urp/lit-shader.html
