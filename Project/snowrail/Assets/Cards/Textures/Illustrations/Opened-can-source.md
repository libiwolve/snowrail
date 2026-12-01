# 开好的罐头插画

2026-12-01：用户指定原桌面 pipeline，doubao 后端；两张原 style 参考各0.65，旧罐头插画 shape 参考0.35。掀起盖片并露出肉豆食物，区分未开封状态。

首轮只替换 ITM-opened-canned-food_face.png 的插画区域；纯插图保存为同目录 ITM-opened-canned-food_art.png。随后按用户反馈将卡面重新排为大字黑体（标题40px、正文30px），因此最终卡面并非仅插画区域改变。GUID、数值与使用逻辑保持；最新后处理见 Card-corrections-20261201.md 和 Tools/rebake_card_corrections.py。

## 实际生成提示词

# prompt (ITM-opened-canned-food) @ 2026-12-01T16:01:16+08:00

开好的罐头.png

--- 实际发送的 prompt ---
2D graphic illustration, hand-drawn everyday objects with slightly irregular ink contours,
bold dark thick contour lines, hard flat solid color blocks,
simplified geometric shapes, minimal hard-edged block shading,
almost no gradients, limited muted retro color palette,
clean vector-like appearance, no brush texture, no canvas grain
scene: 单个已经打开的旧金属食品罐头，三分之四俯视近景，完整主体居中，占画面高度约七成。简单无纹理灰绿色背景，没有地平线。
character: 无人，无手。
prop: 与造型参考同样的普通圆柱形灰色铁皮罐头，有几条横向压筋、轻微凹陷和少量米色旧标签碎片。最重要：罐盖已经完全撬开，圆形盖片仍连接在罐口后缘，向后上方翻起接近直立，清楚露出整个椭圆形开口。开口里面盛着暖棕色肉块和几颗豆子，用少量简单色块表示食物。盖片与罐口之间明显分离，不能仍然盖住罐口。
这是一张必须在小尺寸手牌上辨认出“已打开，可以吃”的状态插画。优先清晰的翘起盖片剪影与可见食物；第三张参考只用于旧铁罐外形，必须改变其封闭顶盖。简洁不规则墨线、大块平涂、最多一层硬边阴影。不要写实金属反射，不要细密划痕，不要蒸汽、餐具、桌面、文字、卡框、纸纹或额外道具。罐头和掀起的盖子都完整留在画面中央，周围留足裁切边距。
all elements simplified into flat graphic sticker shapes,
bold black outline, hard solid color blocks,
no realistic texture, no soft shading, no gradient
follow the drawing style of the attached reference images:
same medium, same line weight, same flat color fills, same level of simplification;
do NOT copy their subject matter, characters, or composition
only reference the shape and silhouette of the reference image,
do NOT adopt its texture, lighting, or material
keep all key elements inside a 10 percent safe margin on all sides,
nothing important cropped by the frame edge
pure illustration only, no text, no letters, no watermark, no signature,
no card frame, no border, no paper texture; the artwork bleeds to all four edges,
no white margin, no inner frame, no vignette
the entire picture is flat 2D vector artwork, including vehicles,
machinery, snow and background scenery; every surface is one flat color,
no photographic detail, no reflections, no soft light, no depth of field;
background and characters share the same flat rendering, no sticker border,
no white die-cut outline, no photographic backdrop
reference images are ordered by influence (1st=0.65, 2=0.65, 3=0.35), the first one dominates; borrow style and silhouettes only, never copy objects, text or layout from them
Avoid: photorealistic, 3D render, watercolor, oil painting, soft gradient, realistic lighting, bloom, glow, volumetric light, detailed fabric texture, detailed metal texture, blurry background, painterly brush strokes, noisy texture, complex shadow, cinematic shading, photo, photograph, photographic, dslr, bokeh, depth of field, specular highlight, ambient occlusion, realistic metal, rust texture, die-cut sticker border, white sticker edge, photographic background
（该 provider 没有 negative 参数，负面词已并以 Avoid: 附在正向末尾）

--- negative ---
photorealistic, 3D render, watercolor, oil painting,
soft gradient, realistic lighting, bloom, glow, volumetric light,
detailed fabric texture, detailed metal texture,
blurry background, painterly brush strokes, noisy texture,
complex shadow, cinematic shading
photo, photograph, photographic, dslr, bokeh, depth of field,
specular highlight, ambient occlusion, realistic metal, rust texture,
die-cut sticker border, white sticker edge, photographic background
