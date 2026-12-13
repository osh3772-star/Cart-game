#ifndef KART_STORYBOOK
#define KART_STORYBOOK

float PaperSeed(float2 p)
{
    float3 h=frac(p.xyx*float3(.1031,.1030,.0973));
    h+=dot(h,h.yzx+33.33);
    return frac((h.x+h.y)*h.z);
}
float Dab(float2 p)
{
    float2 i=floor(p),u=frac(p);
    u=u*u*(3-2*u);
    return lerp(lerp(PaperSeed(i),PaperSeed(i+float2(1,0)),u.x),
                lerp(PaperSeed(i+float2(0,1)),PaperSeed(i+1),u.x),u.y);
}

// A pair of shadow values, a broad light and dabs that stay on the object.
// No view-space paper noise or crawling detail at a distance.
half3 OrchardPaint(float3 p,half3 n,half3 dye,half cast,bool wood)
{
    float2 uv=p.xz+float2(.61,.80)*p.y;
    float3 ray=_WorldSpaceCameraPos-p;
    float nearBrush=1-smoothstep(16,53,length(ray));
    float rim=1-saturate(abs(dot(n,normalize(ray))));
    float light=dot(n,normalize(float3(.37,.87,-.391)));
    float tint=Dab(uv*.58);
    if(wood)
    {
        float2 bark=float2(p.x+p.z*.81,p.y);
        float cut=Dab(bark*float2(2.1,.79));
        float streak=Dab(float2(17*bark.x+4*cut,bark.y*1.31));
        half3 colour=dye*lerp(half3(.77,.71,.76),half3(1.065,1.05,.96),smoothstep(-.27,.41,light));
        colour+=nearBrush*(.038*(streak-.47)-.082*smoothstep(.73,.86,streak));
        colour+=half3(.164,.085,.034)*smoothstep(.64,.86,cut);
        return colour*(.88+.12*cast);
    }
    float brush=Dab(uv*float2(2.34,3.42)+tint*2.37);
    float leaf=Dab(uv*float2(7.27,9.62)+brush*1.25);
    float value=light*.41+n.y*.17+(tint-.5)*.77+(brush-.5)*.33+(leaf-.5)*.10*nearBrush;
    float pool=smoothstep(-.24,-.082,value)*.43+smoothstep(.18,.32,value)*.57;
    half3 shade=half3(.81,.82,.93);
    half3 sun=half3(1.04,1.03,.965);
    float glint=smoothstep(.67,.76,brush+.075*leaf)*smoothstep(-.23,.38,value);
    half3 col=dye*lerp(shade,sun,pool);
    col+=half3(.084,.064,.023)*pool+.078*glint*half3(1,.915,.462);
    col+=half3(.107,.148,.073)*smoothstep(.748,.887,leaf)*nearBrush*(.26+.74*pool);
    col+=float3(.089,.111,.052)*(leaf-.5)*nearBrush;
    col*=.86+.14*cast;
    col=lerp(col,half3(.45,.259,.182),.24*smoothstep(.76,.98,rim));
    return col;
}

half3 MeadowPaint(float2 p,half shade,float distanceToEye,float season)
{
    float wash=Dab(p*.152)*.66+Dab(p*.39)*.34;
    float cloud=smoothstep(.16,.738,wash);
    float patch=Dab(p*.85+wash*1.3);
    float impasto=Dab(p*float2(2.28,3.96)+patch*.48);
    float grain=Dab(p*float2(12,22));
    half3 under=lerp(half3(.605,.762,.522),half3(.825,.901,.657),cloud);
    half3 straw=lerp(half3(.69,.726,.42),half3(.937,.864,.546),cloud);
    half3 c=lerp(under,straw,season*.72);
    float fade=1-smoothstep(13,40,distanceToEye);
    c+=half3(.043,.033,.018)*(patch-.5)*2+.056*(impasto-.5);
    c+=fade*half3(.033,.043,.02)*(grain-.5)*2;
    c+=half3(.036,.033,.016)*smoothstep(.58,.71,.6*impasto+.4*patch);
    return c*lerp(half3(.71,.789,.862),half3(1,1,1),shade);
}
half3 InlayPaint(float3 p,half3 col,float tag,half cast)
{
    float2 u=p.xz;
    float brush=Dab(u*.88);
    float grain=Dab(float2(u.x*.94,u.y*14+brush*2.8));
    float fine=Dab(float2(u.x*3.95,u.y*35+grain*1.3));
    float fade=1-smoothstep(9,36,distance(_WorldSpaceCameraPos,p));
    float strokes=Dab(u*3.47+brush);
    if(tag==210) col+=half3(.159,.1,.061)*((brush-.5)+.6*(strokes-.5)+.44*(fine-.5)*fade);
    else if(tag==211) col+=half3(.108,.127,.08)*((grain-.5)+.53*(fine-.5)*fade-.63*smoothstep(.793,.92,grain));
    return col*lerp(half3(.78,.8,.89),half3(1,1,1),cast);
}
#endif
