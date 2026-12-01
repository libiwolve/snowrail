# 卡牌辨识修订 · 2026-12-01

五张插图使用用户指定原 pipeline、doubao 后端，两张原 style 参考各0.65；列车与空抽屉加 shape 参考0.35。只换实际使用的卡面插画区域，不改数据、玩法或GUID。

罐头、保温炉与地图奖励共七张旧楷体卡面改为现有微软雅黑大字版：标题40px（粗体），正文30px。后处理脚本 Tools/rebake_card_corrections.py；长描述换行、不缩小正文。

## ITM-antibiotics

模型：doubao-seedream-5-0-flash-260915

# prompt (ITM-antibiotics) @ 2026-12-01T16:25:21+08:00

ITM-antibiotics.png

--- 实际发送的 prompt ---
2D graphic illustration, hand-drawn everyday objects with slightly irregular ink contours,
bold dark thick contour lines, hard flat solid color blocks,
simplified geometric shapes, minimal hard-edged block shading,
almost no gradients, limited muted retro color palette,
clean vector-like appearance, no brush texture, no canvas grain
scene: 一盒药品的静物近景，三分之四俯视。灰绿色纯净背景，主体完整且居中。
character: 无人，无手。
prop: 一个略扁的旧米白色小纸药盒，盒侧一条暗红色窄色带，纸盒打开一侧，露出半张银灰色铝塑药板，药板上仅六颗清晰的白色圆药片。简单实用的旧药品包装，不是包，不画剪刀、绷带、背带、医疗箱或棕色瓶。没有任何字母数字。
游戏卡牌纯插图；与前两张参考保持同样的简化墨线和低饱和大块平涂。少量硬边阴影，不画细密纹理。不是照片或3D渲染。不要文字、字母、商标、卡框、纸纹、水印，也不要白色贴纸描边。整个主体完整放在画面中央，四周有安全边距。第三张若有仅参考对象和环境造型，必须完成本次要求的状态变化。
all elements simplified into flat graphic sticker shapes,
bold black outline, hard solid color blocks,
no realistic texture, no soft shading, no gradient
follow the drawing style of the attached reference images:
same medium, same line weight, same flat color fills, same level of simplification;
do NOT copy their subject matter, characters, or composition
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
reference images have equal influence, apply all of them consistently; borrow style and silhouettes only, never copy objects, text or layout from them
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


## ITM-duty-bag

模型：doubao-seedream-5-0-flash-260915

# prompt (ITM-duty-bag) @ 2026-12-01T16:25:24+08:00

ITM-duty-bag.png

--- 实际发送的 prompt ---
2D graphic illustration, hand-drawn everyday objects with slightly irregular ink contours,
bold dark thick contour lines, hard flat solid color blocks,
simplified geometric shapes, minimal hard-edged block shading,
almost no gradients, limited muted retro color palette,
clean vector-like appearance, no brush texture, no canvas grain
scene: 一只完整的旧帆布挎包，三分之四侧面视角。灰绿色简洁背景，物件居中。
character: 无人，无手。
prop: 灰褐色长方形旧帆布单肩挎包，宽布背带松松弯在包后，软布翻盖和两条短皮扣带，侧面有歪斜的补丁；拉链局部磨损。柔软可装物的袋身，轮廓不规则。包盖合上，只露一小角浅色布料。明确是随身储物包而不是工具卷，不出现扳手、钳子、螺丝刀等工具，不画医疗标识。
游戏卡牌纯插图；与前两张参考保持同样的简化墨线和低饱和大块平涂。少量硬边阴影，不画细密纹理。不是照片或3D渲染。不要文字、字母、商标、卡框、纸纹、水印，也不要白色贴纸描边。整个主体完整放在画面中央，四周有安全边距。第三张若有仅参考对象和环境造型，必须完成本次要求的状态变化。
all elements simplified into flat graphic sticker shapes,
bold black outline, hard solid color blocks,
no realistic texture, no soft shading, no gradient
follow the drawing style of the attached reference images:
same medium, same line weight, same flat color fills, same level of simplification;
do NOT copy their subject matter, characters, or composition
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
reference images have equal influence, apply all of them consistently; borrow style and silhouettes only, never copy objects, text or layout from them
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


## EVT-opening-fault

模型：doubao-seedream-5-0-flash-260915

# prompt (EVT-opening-fault) @ 2026-12-01T16:27:13+08:00

EVT-opening-fault.png

--- 实际发送的 prompt ---
2D graphic illustration, hand-drawn everyday objects with slightly irregular ink contours,
bold dark thick contour lines, hard flat solid color blocks,
simplified geometric shapes, minimal hard-edged block shading,
almost no gradients, limited muted retro color palette,
clean vector-like appearance, no brush texture, no canvas grain
scene: 修车棚内车头下半部的维修近景，左前方三分之四视角。灰蓝老式小蒸汽机车侧面的两个车轮、连杆和固定支架为重点，棚门和少量雪地只作简洁背景。
character: 无人，无手。
prop: 必须清楚看到车架下放着两块粗方木组成的临时支撑；车轮旁连杆支架略微垂下，固定螺栓有一个明显未拧紧的间隙。机车停稳，烟囱没有蒸汽，前灯未亮。主体是同一台灰蓝旧蒸汽机车的维修位置，不画废车或严重损毁，不脱轨。
游戏卡牌纯插图；与前两张参考保持同样的简化墨线和低饱和大块平涂。少量硬边阴影，不画细密纹理。不是照片或3D渲染。不要文字、字母、商标、卡框、纸纹、水印，也不要白色贴纸描边。整个主体完整放在画面中央，四周有安全边距。第三张若有仅参考对象和环境造型，必须完成本次要求的状态变化。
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


## EVT-a1-empty

模型：doubao-seedream-5-0-flash-260915

# prompt (EVT-a1-empty) @ 2026-12-01T16:27:26+08:00

EVT-a1-empty.png

--- 实际发送的 prompt ---
2D graphic illustration, hand-drawn everyday objects with slightly irregular ink contours,
bold dark thick contour lines, hard flat solid color blocks,
simplified geometric shapes, minimal hard-edged block shading,
almost no gradients, limited muted retro color palette,
clean vector-like appearance, no brush texture, no canvas grain
scene: 打开的木抽屉近景，三分之四俯视，抽屉占画面主要部分。保留原参考同样的木桌和抽屉造型。
character: 无人，无手。
prop: 抽屉里面已经完全空了，完整露出木质底板和几根稀疏木纹线。没有巧克力，没有包装袋、纸盒或任何可拾取物品。不是关闭的抽屉，抽屉向外拉开，四周略见桌沿。
游戏卡牌纯插图；与前两张参考保持同样的简化墨线和低饱和大块平涂。少量硬边阴影，不画细密纹理。不是照片或3D渲染。不要文字、字母、商标、卡框、纸纹、水印，也不要白色贴纸描边。整个主体完整放在画面中央，四周有安全边距。第三张若有仅参考对象和环境造型，必须完成本次要求的状态变化。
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


## EVT-opening-repaired

模型：doubao-seedream-5-0-flash-260915

# prompt (EVT-opening-repaired) @ 2026-12-01T16:30:07+08:00

EVT-opening-repaired.png

--- 实际发送的 prompt ---
2D graphic illustration, hand-drawn everyday objects with slightly irregular ink contours,
bold dark thick contour lines, hard flat solid color blocks,
simplified geometric shapes, minimal hard-edged block shading,
almost no gradients, limited muted retro color palette,
clean vector-like appearance, no brush texture, no canvas grain
scene: 和第三张故障插图相同的视角、同一台蒸汽机车、同一个车棚的维修位置，修理已经完成。车轮与连杆区域为主体，清楚看出修理前后的变化。
character: 无人，无手。
prop: 车架下的两块临时支撑方木已经完全撤走，地面空出来；原本下垂的连杆支架已牢固就位，连杆水平顺直，螺栓齐整。车头前灯亮成一小块浅暖黄色，侧面蒸汽阀吐出两小团简洁浅色蒸汽表示平稳试车。没有工人，不画运动模糊、火花或剧烈喷烟。
游戏卡牌纯插图；与前两张参考保持同样的简化墨线和低饱和大块平涂。少量硬边阴影，不画细密纹理。不是照片或3D渲染。不要文字、字母、商标、卡框、纸纹、水印，也不要白色贴纸描边。整个主体完整放在画面中央，四周有安全边距。第三张若有仅参考对象和环境造型，必须完成本次要求的状态变化。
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
