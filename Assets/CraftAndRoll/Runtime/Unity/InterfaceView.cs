using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace CraftAndRoll
{
    // Graphics stay alive between frames. Each pool owns one sorting layer,
    // with an independent RectMask2D for the scrollable paper sheet.
    sealed class InterfaceView : IDisposable
    {
        readonly Canvas canvas;
        readonly RectTransform root,left,right;
        readonly Layer[] layers;
        readonly Dictionary<string,Sprite> atlas=new Dictionary<string,Sprite>();
        readonly Font lettering,heading;
        float scale,leftEdge;

        static RectTransform Group(Transform parent,string name)
        {
            var obj=new GameObject(name,typeof(RectTransform));
            var rect=(RectTransform)obj.transform;
            rect.SetParent(parent,false);
            rect.anchorMin=rect.anchorMax=new Vector2(0,1);
            rect.pivot=new Vector2(.5f,.5f);
            return rect;
        }

        static Color ColorOf(int rgb,float alpha=1) => new Color(
            ((rgb>>16)&255)/255f,((rgb>>8)&255)/255f,(rgb&255)/255f,alpha);

        static void Set(RectTransform rect,Box box,float rotation=0)
        {
            var size=new Vector2(box.w,box.h);
            var position=new Vector2(box.MidX,-box.MidY);
            if(rect.sizeDelta!=size) rect.sizeDelta=size;
            if(rect.anchoredPosition!=position) rect.anchoredPosition=position;
            var turn=rotation==0?Quaternion.identity:Quaternion.AngleAxis(rotation,Vector3.forward);
            if(rect.localRotation!=turn) rect.localRotation=turn;
        }

        public InterfaceView()
        {
            var owner=new GameObject("Craft & Roll • HUD",typeof(RectTransform),typeof(Canvas));
            canvas=owner.GetComponent<Canvas>();
            canvas.renderMode=RenderMode.ScreenSpaceOverlay;
            canvas.referencePixelsPerUnit=100;
            canvas.sortingOrder=10;
            lettering=Art.Require<Font>("Fonts/CraftSans");
            heading=Art.Require<Font>("Fonts/CraftSerif");
            foreach(var s in Resources.LoadAll<Sprite>("Interface")) atlas[s.name]=s;
            if(!atlas.ContainsKey("ui-plate")) throw new InvalidOperationException("The HUD sprite sheet has not been imported");
            RectTransform Side(string id)
            {
                var rect=Group(canvas.transform,id);
                var graphic=rect.gameObject.AddComponent<Image>();
                graphic.raycastTarget=false; graphic.color=ColorOf(0x1c1221);
                return rect;
            }
            left=Side("Left margin"); right=Side("Right margin");
            root=Group(canvas.transform,"Portrait safe frame");
            root.gameObject.AddComponent<RectMask2D>();
            layers=new[]{new Layer(this,"Controls"),new Layer(this,"Notebook"),new Layer(this,"Notices")};
            layers[1].rect.gameObject.AddComponent<RectMask2D>();
        }

        public void Resize(Camera lens,Session game,int w,int h,Rect safe)
        {
            float width=Mathf.Min(w,h*.65f);
            scale=width/Workshop.Width;
            leftEdge=(w-width)*.5f;
            float height=h/scale;
            canvas.scaleFactor=scale;
            float inset=leftEdge/scale;
            Set(left,new Box(-1,0,inset+1,height));
            Set(right,new Box(inset+390,0,inset+1,height));
            Set(root,new Box(inset,0,390,height));
            Set(layers[0].rect,new Box(0,0,390,height));
            Set(layers[2].rect,new Box(0,0,390,height));
            lens.rect=new Rect(leftEdge/w,0,width/w,1);
            float top=Mathf.Max(0,h-safe.yMax)/scale;
            float bottom=Mathf.Max(0,safe.yMin)/scale;
            game.Resize(height,top,bottom);
        }
        public Point Local(Vector2 point) => new Point((point.x-leftEdge)/scale,(Screen.height-point.y)/scale);
        public void Paint(Pad ui)
        {
            Set(layers[1].rect,ui.window);
            foreach(var layer in layers) layer.Begin();
            foreach(var m in ui.marks)
            {
                Box box=m.box;
                if(m.layer==1)
                {
                    if(box.Bottom<ui.scroll-10 || box.y>ui.scroll+ui.window.h+10) continue;
                    box=box.Move(-ui.window.x,-ui.scroll);
                }
                layers[m.layer].Show(m,box);
            }
            foreach(var layer in layers) layer.End();
        }
        public void Dispose() => Art.Remove(canvas.gameObject);

        sealed class Layer
        {
            public readonly RectTransform rect;
            readonly InterfaceView view;
            readonly List<Widget> widgets=new List<Widget>();
            int used,previous;

            public Layer(InterfaceView view,string name)
            {
                this.view=view;
                rect=Group(view.root,name);
            }
            public void Begin() => used=0;
            public void Show(Mark mark,Box box)
            {
                if(used==widgets.Count) widgets.Add(new Widget(rect,view));
                widgets[used++].Paint(mark,box);
            }
            public void End()
            {
                for(int i=used;i<previous;i++) widgets[i].Hide();
                previous=used;
            }
        }

        sealed class Widget
        {
            readonly RectTransform rect;
            readonly InterfaceView view;
            Text label;
            Image image;
            Shadow textShade,imageShade;
            string sprite;
            bool text,shown;
            public Widget(Transform parent,InterfaceView view)
            {
                this.view=view;
                rect=Group(parent,"Ink");
            }
            T Graphic<T>(string name,out Shadow shade) where T:Graphic
            {
                var child=Group(rect,name);
                child.anchorMin=Vector2.zero; child.anchorMax=Vector2.one;
                child.offsetMin=child.offsetMax=Vector2.zero;
                var graphic=child.gameObject.AddComponent<T>();
                graphic.raycastTarget=false;
                shade=child.gameObject.AddComponent<Shadow>();
                shade.effectDistance=new Vector2(0,name=="Text"?-1.42f:-2.47f);
                shade.effectColor=ColorOf(0x250e16,name=="Text"?.48f:.44f);
                shade.enabled=false;
                return graphic;
            }

            public void Hide() { shown=false; rect.Show(false); }
            public void Paint(Mark mark,Box b)
            {
                bool isText=mark.text!=null;
                if(isText && !label)
                {
                    label=Graphic<Text>("Text",out textShade);
                    label.supportRichText=false;
                    label.horizontalOverflow=HorizontalWrapMode.Overflow;
                    label.verticalOverflow=VerticalWrapMode.Overflow;
                    label.lineSpacing=.94f;
                }
                if(!isText && !image)
                {
                    image=Graphic<Image>("Sprite",out imageShade);
                    image.pixelsPerUnitMultiplier=2;
                }
                if(!shown || isText!=text)
                {
                    if(label) label.enabled=isText;
                    if(image) image.enabled=!isText;
                    rect.Show(true); text=isText; shown=true;
                }
                Set(rect,b,mark.rotation);
                var tint=ColorOf(mark.color,mark.alpha);
                if(isText)
                {
                    var font=mark.serif?view.heading:view.lettering;
                    if(label.font!=font) label.font=font;
                    if(label.fontSize!=mark.size) label.fontSize=mark.size;
                    var anchor=mark.align==Align.Left?TextAnchor.MiddleLeft:mark.align==Align.Right?TextAnchor.MiddleRight:TextAnchor.MiddleCenter;
                    if(label.alignment!=anchor) label.alignment=anchor;
                    if(label.text!=mark.text) label.text=mark.text;
                    if(label.color!=tint) label.color=tint;
                    if(textShade.enabled!=mark.shade) textShade.enabled=mark.shade;
                }
                else
                {
                    if(sprite!=mark.sprite)
                    {
                        sprite=mark.sprite;
                        image.sprite=sprite==null?null:view.atlas[sprite];
                        image.type=image.sprite && image.sprite.border.sqrMagnitude>0 ? Image.Type.Sliced:Image.Type.Simple;
                        image.preserveAspect=sprite!=null && !sprite.StartsWith("ui-",StringComparison.Ordinal);
                    }
                    if(image.color!=tint) image.color=tint;
                    if(imageShade.enabled!=mark.shade) imageShade.enabled=mark.shade;
                }
            }
        }
    }
}
