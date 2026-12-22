import base64
import io
import xml.etree.ElementTree as ET
from pathlib import Path
from PIL import Image, ImageDraw

def element(parent, tag, body=None, **attrs):
    child = ET.SubElement(parent,tag,attrs)
    child.text = body
    return child

def label(parent, title):
    element(element(parent,"text"),"locale_1033",title)

root=ET.Element("RhinoUI",major_ver="3",minor_ver="0",guid="47b3a5cc-8a68-44c0-85c1-a582f47105b6",localize="False",default_language_id="1033",dpi_scale="100")
group_item="822e4ff8-22af-4655-b007-8d2616bf09df"
toolbar_id="10329695-7c5e-441a-a870-0e217175560a"
macro_id="9c321959-1f91-44d0-8641-ee51e19ce2e2"
bitmap_id="8856877a-89a8-4590-ad3e-df1fed4c3a9c"
group=element(element(root,"tool_bar_groups"),"tool_bar_group",guid="de0edc53-254d-4c8d-81ed-805cd2ca123a",dock_bar_guid32="0232ff7a-d47e-42ab-adb4-c443a723b794",dock_bar_guid64="1fc86f00-461f-4baa-926f-6fcda19f0839",active_tool_bar_group=group_item,single_file="False",hide_single_tab="True",point_floating="100,150")
label(group,"BlackFox Profile Builder")
item=element(group,"tool_bar_group_item",guid=group_item,major_version="1",minor_version="1")
label(item,"Profile Builder")
element(item,"tool_bar_id",toolbar_id)
toolbar=element(element(root,"tool_bars"),"tool_bar",guid=toolbar_id,bitmap_id=bitmap_id)
label(toolbar,"Profile Builder")
button=element(toolbar,"tool_bar_item",guid="73712c75-27c4-4070-ba46-ecf3f7704734")
label(button,"Open Profile Builder")
element(button,"left_macro_id",macro_id)
macro=element(element(root,"macros"),"macro_item",guid=macro_id,bitmap_id=bitmap_id)
label(macro,"Open Profile Builder")
element(macro,"script","! _BlackFoxProfileBuilder")
bitmaps=element(root,"bitmaps")
for label_name,size in (("small",16),("normal",24),("large",32)):
    layer=Image.new("RGBA",(96,96))
    draw=ImageDraw.Draw(layer)
    draw.ellipse((0,0,95,95),fill=(21,46,74,255))
    outline=[(5,5),(19,5),(19,8),(14,9),(14,15),(19,16),(19,19),(5,19),(5,16),(10,15),(10,9),(5,8)]
    draw.polygon([(x*4,y*4) for x,y in outline],fill=(229,241,252,255))
    with io.BytesIO() as data:
        layer.resize((size,size),Image.Resampling.LANCZOS).save(data,"PNG")
        strip=element(bitmaps,label_name+"_bitmap",item_width=str(size),item_height=str(size))
        element(strip,"bitmap_item",guid=bitmap_id,index="0")
        element(strip,"bitmap",base64.b64encode(data.getvalue()).decode("ascii"))
ET.indent(root)
ET.ElementTree(root).write(Path(__file__).with_name("BlackFox.ProfileRhino.rui"),encoding="utf-8",xml_declaration=True)
