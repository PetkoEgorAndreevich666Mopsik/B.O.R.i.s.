#ifndef BORIS_ISLAND_SALOON_INCLUDED
#define BORIS_ISLAND_SALOON_INCLUDED

// Relative to the centre of the clear opening, in metres. The passenger
// walks in the ship's frame, not in repeating window UVs. A soft stop
// lets them lean towards one window before carrying on down the aisle.
float IslandPassenger(float2 position, float phase, float seed, float side, float aa, float angle)
{
    float arriving = step(55, phase);
    float time = phase - lerp(19.5, 92, arriving) - (seed - .5) * 2.6
                - lerp(2.1 * side, -3.6 * (1 - side), arriving);
    float duration = lerp(6.6, 8.7, arriving);
    if (abs(time) >= duration) return 0;

    float direction = lerp(1 - 2 * side, 2 * side - 1, arriving);
    float wait = lerp(.75, 1.52, arriving);
    float2 ends = float2(time - wait, time + wait);
    float2 ramp = sqrt(ends * ends + .19);
    float travel = time + .5 * (ramp.x - ramp.y);
    float walking = 1 + .5 * (ends.x / ramp.x - ends.y / ramp.y);
    float stop = lerp(-3.33 + 4.32 * side, 2.38, arriving);
    float stride = travel * (1.04 + .13 * seed);
    float pace = stride * 5.1;
    float2 p = position - float2(stop + direction * stride,
        -.12 + .047 * seed + walking * .026 * sin(2 * pace));

    // A coat flaring down from the shoulders, a neck and a slightly
    // inclined head. The shoulder line turns towards the glass at rest.
    // Project a rounded profile rather than flattening the traveller against
    // the glass when the bow swings towards the viewer.
    p.x *= angle;
    float glance = sin(time * 1.7);
    float profile = lerp(.48 + .22 * glance, 1, walking);
    float lean = direction * (.062 * walking + .028 * glance);
    float2 head = p - float2(lean, .086);
    head.x -= .12 * direction * head.y;
    float crown = length(float2(head.x, head.y * .83)) - .118;
    float2 brim = head - float2(.042 * direction * profile, .054);
    float2 face = head - float2(.108 * direction * profile, -.018);
    float nose = length(face) - .027;
    float cap = length(float2(brim.x * .83, brim.y * 6)) - .119;
    float collar = length(float2(p.x - lean * .7, (p.y + .105) * .92)) - .113;
    float breadth = .277 - .057 * walking + .016 * sin(pace) * walking;
    float2 coat = float2(p.x - lean * .34, p.y + .245);
    float shoulder = length(float2(max(abs(coat.x) - breadth + .148, 0),
                                     max(coat.y, 0))) - .148;
    float shape = min(min(min(crown, nose), cap), min(collar, shoulder));
    return (1 - smoothstep(-aa, aa, shape)) * (1 - smoothstep(duration - 1.3, duration, abs(time)));
}

half3 IslandSaloon(float3 local, half3 tint, float phase, float seed, float dusk, half3 pane, float fade)
{
    float side = step(0, local.z);
    float row = step(10, local.y);
    float bay = floor((local.x + 23.85) / 2.16);
    float2 q = local.xy - float2(-22.77 + 2.16 * bay, 7.86 + 3.87 * row);
    float cell = bay - row;
    float width = frac(cell / 5) < .1 ? .565 : .805;
    float light = paintHash(float2(bay, row));
    float random = paintHash(float2(bay + 29 * side, 8 + row + seed));
    float2 footprint = fwidth(local.xy);
    float aa = clamp(.55 * max(footprint.x, footprint.y), .021, .23);

    // The original dark panes stay dark except for a single cabin on
    // each deck. Stagger the switches and let the filament come up to heat.
    float on = phase - 2.1 * seed;
    float target = lerp(7 + 7 * side, 12 - 4 * side, row);
    float active = 1 - step(.5, abs(bay - target));
    float first = lerp(13.4 + 4.7 * side, 25.6 + 2.9 * side, row);
    float second = lerp(82.8 + 3.1 * side, 96.1 - 7.3 * side, row);
    float start = phase < 55 ? first : second;
    float lit = active * smoothstep(start, start + .84, on)
                * (1 - smoothstep(start + 16, start + 17.6, on));
    float warm = step(tint.b, tint.r);
    float power = max(warm, lit);
    half3 source = lerp(half3(.78, .435, .183), tint, warm);

    // Curtain hangs just inside the glass. The header is fixed, the hem
    // breathes gently and a few curtains are drawn part way on arrival.
    float hem = saturate(.52 - .59 * q.y);
    float wind = phase * (.69 + .39 * random) + random * 16;
    float draw = active * (1 - smoothstep(start + .68, start + 3.48, on));
    float inset = .05 + .22 * random + .36 * draw + hem * (.063 * sin(wind + hem)
                  + .029 * sin(1.72 * wind) + .065 * hem);
    float clothX = width - q.x * (random < .5 ? -1 : 1) - inset;
    float cloth = (1 - smoothstep(-aa, aa, clothX)) * max(active, smoothstep(.09, .32, random));
    float fold = .56 + .14 * sin(clothX * 30) * (1 - smoothstep(.03, .1, aa));

    // A short oblique sightline behind the glass. Limit the apparent
    // depth at grazing angles where only the reveals would be visible.
    float passenger = 0;
    if (row < .5 && power > .001)
    {
        float3 ray = local - TransformWorldToObject(_WorldSpaceCameraPos);
        float2 behind = float2(local.x, q.y) + .62 * ray.xy / max(abs(ray.z), .78 * length(ray.xy) + .001);
        float angle = max(.48, abs(ray.z) / max(.1, length(ray.xz)));
        passenger = IslandPassenger(behind, phase, seed, side, aa * angle + .013, angle);
    }
    float seat = (1 - smoothstep(-.56, -.42, q.y + .12 * light)) * step(.35, light);
    float detail = 1 - fade * (.34 * smoothstep(.62, .85, abs(q.y)) + .39 * seat);
    float interior = (.78 + .37 * light) * (.72 + .41 * smoothstep(-.6, .26, q.y)) * detail;
    float shadow = 1 - passenger * (.86 - .22 * seat);
    float transmission = lerp(shadow, fold, cloth * (.52 + .48 * fade));
    half3 glow = source * half3(1.19, .91, .67) * (interior * transmission);
    return pane * (1 - .43 * power * dusk) + glow * (dusk * power);
}

#endif
