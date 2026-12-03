#version 330 core
// EarthView  realisticky render Zeme s osvetlenim Slnka v realnom case.
// Cely globus sa pocita per-pixel (ray casting na gulu), takze je ostry v kazdom priblizeni.

in vec2 vNdc;
out vec4 fragColor;

uniform vec3  uCamPos;      // poloha kamery (ECEF, polomery Zeme)
uniform vec3  uFwd, uRight, uUp;
uniform float uTanHalf;
uniform float uAspect;
uniform vec3  uSunDir;      // jednotkovy vektor k Slnku (ECEF)
uniform float uGmst;        // hviezdny cas (rad)  otacanie hviezd

uniform sampler2DArray uDayA;
uniform sampler2DArray uDayB;
uniform float uDayMix;      // 0 = DayA, 1 = DayB (sezonne prelinanie)
uniform ivec2 uDayTiles;
uniform sampler2DArray uNight;
uniform ivec2 uNightTiles;
uniform sampler2D uClouds;

uniform int uHasDay;
uniform int uHasNight;
uniform int uHasClouds;
uniform int uClouds_On;
uniform int uLights_On;
uniform int uAtmo_On;
uniform int uGrid_On;
uniform int uStars_On;
uniform float uExposure;
uniform float uCloudOpacity;
uniform int   uMilkyWay_On;    // Mliecna draha zap./vyp.
uniform float uMilkyWayOpacity;  // viditelnost Mliecnej drahy 0..1
uniform int   uNightDark_On;   // stmavenie noci zap./vyp.
uniform float uNightDarkness;  // intenzita ciernej na nocnej strane 0..1
uniform vec3  uAtmoColor;      // farba rozptylu (0,0,0 = predvolena modra)
uniform float uAtmoStrength;   // viditelnost atmosfery 0..1.5  // 0..1 viditelnost oblakov
uniform int uDebug;         // diagnostika (F9): 0 normal, 1 den, 2 oblaky, 3 noc, 4 NaN

const float PI = 3.14159265358979;
const float ATM = 1.022;   // vonkajsi okraj atmosfery

float hash13(vec3 p) {
    p = fract(p * 0.1031);
    p += dot(p, p.zyx + 31.32);
    return fract((p.x + p.y) * p.z);
}

// ---------------------------------------------------------------------------
// Mliecna draha - poloha podla galaktickych suradnic (J2000), v rovnakej
// inercialnej sustave ako hviezdy, takze sa otaca spolu s nimi.
const vec3 GAL_NP = vec3(-0.86767, -0.19808, 0.45598);   // severny galakticky pol
const vec3 GAL_C  = vec3(-0.05488, -0.87344, -0.48383);   // stred Galaxie (Strelec)
const vec3 GAL_Y  = vec3(0.49411, -0.44483, 0.74698);   // galakticka dlzka 90 st.

float vnoise(vec3 p) {
    vec3 i = floor(p), f = fract(p);
    f = f * f * (3.0 - 2.0 * f);
    float a = hash13(i), b = hash13(i + vec3(1,0,0)), c = hash13(i + vec3(0,1,0)), d = hash13(i + vec3(1,1,0));
    float e = hash13(i + vec3(0,0,1)), g = hash13(i + vec3(1,0,1)), h = hash13(i + vec3(0,1,1)), k = hash13(i + vec3(1,1,1));
    return mix(mix(mix(a, b, f.x), mix(c, d, f.x), f.y), mix(mix(e, g, f.x), mix(h, k, f.x), f.y), f.z);
}

float fbm(vec3 p) {
    float s = 0.0, a = 0.5;
    for (int o = 0; o < 5; o++) { s += a * vnoise(p); p = p * 2.03 + 17.1; a *= 0.5; }
    return s;
}

vec3 milkyWay(vec3 d) {
    float c = cos(uGmst), s = sin(uGmst);
    d = vec3(c * d.x - s * d.y, s * d.x + c * d.y, d.z);
    float b = asin(clamp(dot(d, GAL_NP), -1.0, 1.0));          // galakticka sirka
    float l = atan(dot(d, GAL_Y), dot(d, GAL_C));               // galakticka dlzka (-pi..pi)
    float core = exp(-l * l / 2.2);                             // zjasnenie k stredu Galaxie
    float w = 0.06 + 0.06 * exp(-l * l / 0.6);                  // hrubka pasu (vydutie pri strede)
    float band = exp(-(b * b) / (w * w));
    float bulge = exp(-l * l / 0.12 - b * b / 0.012);
    float lum = band * (0.25 + 0.75 * core) + bulge * 0.7;
    // oblacna struktura hviezdnych mracien
    float n1 = fbm(d * 6.0), n2 = fbm(d * 22.0), n3 = fbm(d * 70.0);
    float clump = pow(clamp(n1 * 1.8 - 0.45, 0.0, 1.5), 2.0);
    lum *= 0.08 + 1.9 * clump * (0.55 + 0.9 * n2) * (0.75 + 0.5 * n3);
    // tmavy prachovy pas (Velka trhlina)
    float rw = 0.022 + 0.03 * core;
    float rift = exp(-pow((b - 0.012 * sin(l * 3.0)) / rw, 2.0)) * smoothstep(0.30, 0.70, fbm(d * 13.0 + 3.0));
    lum *= 1.0 - 0.92 * rift * (0.5 + 0.5 * core);
    // farba: modrobiele hviezdne mraky, teple jadro, slabe ruzove hmloviny
    vec3 col = mix(vec3(0.62, 0.72, 1.0), vec3(1.0, 0.88, 0.72), core * 0.7);
    col = mix(col, vec3(1.0, 0.55, 0.65), smoothstep(0.62, 0.8, n2) * band * 0.35);
    return col * max(lum, 0.0) * 0.10;
}

vec3 starField(vec3 d) {
    // otocit do inercialnej sustavy, aby hviezdy stali voci vesmiru
    float c = cos(uGmst), s = sin(uGmst);
    d = vec3(c * d.x - s * d.y, s * d.x + c * d.y, d.z);
    vec3 col = vec3(0.0);
    for (int layer = 0; layer < 2; layer++) {
        // bunky su vzdy vacsie ako niekolko pixelov a prehladavame aj susedne bunky,
        // takze hviezda sa pri pohybe neoreze a neblika
        float scale = layer == 0 ? 520.0 : 1050.0;
        float thr   = layer == 0 ? 0.9978 : 0.9972;
        vec3 p = d * scale;
        float px = max(length(fwidth(p)) * 0.7, 1e-4);   // velkost pixela v jednotkach mriezky
        vec3 base = floor(p);
        for (int i = -1; i <= 1; i++)
        for (int j = -1; j <= 1; j++)
        for (int k = -1; k <= 1; k++) {
            vec3 cell = base + vec3(float(i), float(j), float(k));
            float h = hash13(cell + float(layer) * 17.0);
            if (h > thr) {
                vec3 center = cell + vec3(hash13(cell + 1.3), hash13(cell + 2.7), hash13(cell + 5.1));
                vec3 v = center - p;
                v -= d * dot(v, d);                   // vzdialenost kolmo na smer pohladu
                float dist = length(v) / px;          // v pixeloch
                float mag = pow(hash13(cell + 9.1), 7.0);
                float b = (layer == 0 ? 2.0 : 0.85) * mag + (layer == 0 ? 0.10 : 0.05);
                vec3 tint = mix(vec3(0.75, 0.85, 1.0), vec3(1.0, 0.86, 0.72), hash13(cell + 4.4));
                // siroky profil (~1,5 px) - stabilny pri subpixelovom pohybe
                col += tint * b * 0.7 * exp(-dist * dist * 0.85);
            }
        }
    }
    return col;
}


vec2 wrapDeriv(vec2 d) { // derivacia u cez svik 180
    return d - sign(d) * step(0.5, abs(d));
}

vec4 sampleTiled(sampler2DArray tex, ivec2 tiles, vec2 uv, vec2 dx, vec2 dy) {
    vec2 t = uv * vec2(tiles);
    vec2 cell = clamp(floor(t), vec2(0.0), vec2(tiles) - 1.0);
    vec2 local = clamp(t - cell, vec2(0.0), vec2(1.0));
    float layer = cell.y * float(tiles.x) + cell.x;
    return textureGrad(tex, vec3(local, layer), dx * vec2(tiles), dy * vec2(tiles));
}

// pow() so zapornym zakladom je v GLSL nedefinovane (AMD vracia NaN) - vsade osetrene
vec3 toLinear(vec3 c) { return pow(max(c, vec3(0.0)), vec3(2.2)); }
float sq(float x) { return x * x; }

vec3 tonemap(vec3 x) {
    x *= uExposure;
    return clamp((x * (2.51 * x + 0.03)) / (x * (2.43 * x + 0.59) + 0.14), 0.0, 1.0);
}

// ---------------------------------------------------------------------------
// Atmosfera: jednoduchy rozptyl svetla (Rayleigh) v exponencialnej vrstve.
// Opar hustne smerom k okraju disku a mimo disku vytvara ziariaci lem.
const float ATM_R = 1.06;      // vonkajsi polomer atmosfery (zvyraznena hrubka)
const float ATM_H = 0.0065;     // husta vrstva pri povrchu
const float ATM_H2 = 0.020;     // riedka siroka ziara     // vyskova skala hustoty (zvyraznena)
const vec3  ATM_BETA = vec3(0.26, 0.58, 1.0);   // modra sa rozptyluje najviac

float atmDensity(vec3 p) { float h = max(length(p) - 1.0, 0.0); return exp(-h / ATM_H) + 0.07 * exp(-h / ATM_H2); }

vec3 atmSunColor(float mu) {     // slnecne svetlo po prechode atmosferou - pri nizkom Slnku slabsie a cervenkaste
    return exp(-ATM_BETA * 0.10 / (max(mu, 0.0) + 0.035));
}

vec3 atmosphere(vec3 ro, vec3 rd, float tEnd, vec3 sun, out vec3 transmit) {
    transmit = vec3(1.0);
    float b = dot(ro, rd);
    float c = dot(ro, ro) - ATM_R * ATM_R;
    float disc = b * b - c;
    if (disc <= 0.0) return vec3(0.0);
    float s = sqrt(disc);
    float t0 = max(-b - s, 0.0);
    float t1 = min(-b + s, tEnd);
    if (t1 <= t0) return vec3(0.0);
    float tp = clamp(-b, t0, t1);                // najhustejsie miesto luca
    vec3 sum = vec3(0.0);
    float od = 0.0;
    const int N = 10;
    // dve casti [t0,tp] a [tp,t1], vzorky zahustene smerom k tp
    for (int part = 0; part < 2; part++) {
        float L = part == 0 ? (tp - t0) : (t1 - tp);
        if (L <= 0.0) continue;
        for (int k = 0; k < N; k++) {
            float x = (float(k) + 0.5) / float(N);
            float t = part == 0 ? tp - L * x * x : tp + L * x * x;
            float dt = 2.0 * L * x / float(N);
            vec3 p = ro + rd * t;
            float d = atmDensity(p) * dt;
            float mu = dot(normalize(p), sun);
            float lit = smoothstep(-0.04, 0.03, mu);    // tien Zeme
            sum += d * lit * atmSunColor(mu) * exp(-od * 6.0 * ATM_BETA);
            od += d;
        }
    }
    transmit = exp(-od * 8.0 * ATM_BETA);
    float cosT = dot(rd, sun);
    float phaseR = 0.75 * (1.0 + cosT * cosT);
    float g = 0.72;                               // dopredny rozptyl (ziara pri protisvetle)
    float phaseM = (1.0 - g * g) / pow(max(1.0 + g * g - 2.0 * g * cosT, 1e-4), 1.5) * 0.02;
    // farba a sila atmosfery (ak aplikacia nenastavi, pouzije sa predvolena modra)
    bool defaults = dot(uAtmoColor, uAtmoColor) < 1e-6;
    vec3 tint = defaults ? vec3(0.17, 0.42, 1.0) : uAtmoColor;
    float strength = defaults ? 1.0 : max(uAtmoStrength, 0.0);
    transmit = mix(vec3(1.0), transmit, clamp(strength, 0.0, 1.0));
    return sum * (tint * 10.0 * phaseR + mix(vec3(1.0, 0.9, 0.8), tint, 0.5) * phaseM * 7.0) * strength;
}

void main() {
    vec3 ro = uCamPos;
    vec3 rd = normalize(uFwd + uRight * (vNdc.x * uAspect * uTanHalf) + uUp * (vNdc.y * uTanHalf));

    float b = dot(ro, rd);
    float c = dot(ro, ro) - 1.0;
    float disc = b * b - c;
    bool hit = disc >= 0.0 && (-b - sqrt(max(disc, 0.0))) > 0.0;

    // Normala  pri minuti pouzijeme najblizsi bod (spojite derivacie na okraji)
    float tHit = -b - sqrt(max(disc, 0.0));
    vec3 pClosest = ro + rd * (-b);
    vec3 n = hit ? normalize(ro + rd * tHit) : normalize(pClosest);

    float lat = asin(clamp(n.z, -1.0, 1.0));
    float lon = atan(n.y, n.x);
    vec2 uv = vec2((lon + PI) / (2.0 * PI), (0.5 * PI - lat) / PI);
    vec3 sun = normalize(uSunDir);
    vec2 duvdx = dFdx(uv); duvdx.x = wrapDeriv(vec2(duvdx.x, 0.0)).x;
    vec2 duvdy = dFdy(uv); duvdy.x = wrapDeriv(vec2(duvdy.x, 0.0)).x;

    vec3 col;

    // derivacie musia byt pocitane v uniformnom toku riadenia
    float latD = degrees(lat), lonD = degrees(lon);
    vec2 gridCoord = vec2(lonD, latD) / 15.0;
    vec2 gridFw = fwidth(gridCoord) * 1.2;
    gridFw.x = min(gridFw.x, 0.5);
    float latFw = fwidth(latD);
    float sd = sqrt(max(disc, 0.0));
    float sdFw = max(fwidth(sd), 1e-5);

    // Vsetky textury citame vzdy (mimo podmienok) - niektore ovladace maju chyby
    // pri vzorkovani textur v podmienenych vetvach.
    vec3 texDayA  = sampleTiled(uDayA,  uDayTiles,   uv, duvdx, duvdy).rgb;
    vec3 texDayB  = sampleTiled(uDayB,  uDayTiles,   uv, duvdx, duvdy).rgb;
    vec3 texNight = sampleTiled(uNight, uNightTiles, uv, duvdx, duvdy).rgb;
    float texCloud = textureGrad(uClouds, uv, duvdx, duvdy).r;
    // tien oblakov: bod, z ktoreho by oblak zatienil povrch (pri nizkom Slnku dlhsi tien)
    vec3 sunT = sun - n * dot(n, sun);
    float sunTl = length(sunT);
    float shOff = 0.0035 * clamp(sunTl / max(dot(n, sun), 0.2), 0.0, 4.0);
    vec3 nSh = normalize(n + (sunTl > 1e-5 ? sunT / sunTl : vec3(0.0)) * shOff);
    vec2 uvSh = vec2((atan(nSh.y, nSh.x) + PI) / (2.0 * PI), (0.5 * PI - asin(clamp(nSh.z, -1.0, 1.0))) / PI);
    float texCloudSh = textureGrad(uClouds, uvSh, duvdx, duvdy).r;
    float useDay    = uHasDay == 1 ? 1.0 : 0.0;
    float useClouds = (uHasClouds == 1 && uClouds_On == 1) ? 1.0 : 0.0;
    // hviezdy v uniformnom toku (pouzivaju derivacie)
    vec3 stars = uStars_On == 1 ? starField(rd) * 0.6 : vec3(0.0);
    if (uMilkyWay_On == 1 && uMilkyWayOpacity > 0.001 && (!hit || sd / sdFw < 1.5))
        stars += milkyWay(rd) * clamp(uMilkyWayOpacity, 0.0, 1.0);
    float useLights = (uHasNight == 1 && uLights_On == 1) ? 1.0 : 0.0;

    if (uDebug == 1) { fragColor = vec4(hit ? texDayA : vec3(0.0), 1.0); return; }
    if (uDebug == 2) { fragColor = vec4(hit ? vec3(texCloud) : vec3(0.0), 1.0); return; }
    if (uDebug == 3) { fragColor = vec4(hit ? texNight : vec3(0.0), 1.0); return; }

    if (hit) {
        float cosz = dot(n, sun);
        float viewCos = clamp(dot(n, -rd), 0.0, 1.0);

        vec3 albedoSrgb = mix(vec3(0.05, 0.08, 0.2), mix(texDayA, texDayB, clamp(uDayMix, 0.0, 1.0)), useDay);
        vec3 albedo = toLinear(albedoSrgb);
        // maska vody z farby (Blue Marble ma tmavomodry ocean)
        float water = smoothstep(0.03, 0.10, albedoSrgb.b - max(albedoSrgb.r, albedoSrgb.g)) *
                      (1.0 - smoothstep(0.35, 0.55, albedoSrgb.b));

        float cloud = smoothstep(0.08, 0.95, texCloud) * useClouds * clamp(uCloudOpacity, 0.0, 1.0);

        float lit = max(cosz, 0.0);
        float dayW = smoothstep(-0.10, 0.08, cosz);       // makky terminator (sumrak)

        // den  zem
        vec3 dayCol = albedo * (lit * 1.25 + 0.015);
        // odlesk Slnka na vode
        vec3 h = normalize(sun - rd);
        float nh = max(dot(n, h), 0.0);
        float spec = pow(nh, 600.0) * 0.55 + pow(nh, 60.0) * 0.035;
        float fres = 0.02 + 0.98 * pow(max(1.0 - viewCos, 0.0), 5.0);
        dayCol += vec3(1.0, 0.92, 0.8) * spec * water * lit * (1.0 - cloud);
        dayCol += vec3(0.05, 0.1, 0.2) * fres * water * lit * 0.6;

        // tien oblakov na povrchu (posunuty od Slnka) + oblaky
        float cloudSh = smoothstep(0.08, 0.95, texCloudSh) * useClouds * clamp(uCloudOpacity, 0.0, 1.0);
        dayCol *= 1.0 - cloudSh * 0.55;
        vec3 cloudCol = vec3(0.92, 0.94, 0.97) * (lit * 1.15 + 0.01);
        dayCol = mix(dayCol, cloudCol, cloud);

        // noc  svetla miest
        float nk = uNightDark_On == 1 ? clamp(uNightDarkness, 0.0, 1.0) : 0.0;
        vec3 nightCol = (albedo * 0.0025 + vec3(0.0005, 0.0008, 0.0015)) * (1.0 - nk);
        vec3 lights = toLinear(texNight) * vec3(1.0, 0.85, 0.62);
        // stmavenie: potlac modrasty podklad nocnej textury, ponechaj len svetla miest
        float nl = dot(texNight, vec3(0.299, 0.587, 0.114));
        float warm = clamp((texNight.r - texNight.b) * 4.0 + 0.5, 0.0, 1.0);
        float keep = smoothstep(0.07 + 0.07 * nk, 0.26, nl) * mix(0.7, 1.0, warm);
        lights *= mix(1.0, keep, nk);
        nightCol += lights * 1.6 * (1.0 - cloud * 0.75) * useLights;
        nightCol = mix(nightCol, vec3(0.006, 0.007, 0.01) * (1.0 - nk * 0.85), cloud * 0.6);
        float nightW = 1.0 - smoothstep(-0.12, 0.02, cosz);

        col = dayCol * dayW + nightCol * nightW;
        // stmavenie k okraju disku - zvyrazni objem gule
        col *= mix(0.5, 1.0, pow(viewCos, 0.5));

        if (uGrid_On == 1) {
            vec2 gl = abs(fract(gridCoord - 0.5) - 0.5) / max(gridFw, vec2(1e-5));
            float line = 1.0 - min(min(gl.x, gl.y), 1.0);
            float eq = 1.0 - min(abs(latD) / max(latFw * 1.6, 1e-5), 1.0);
            col = mix(col, vec3(0.55, 0.75, 1.0) * 0.5, line * 0.35);
            col = mix(col, vec3(1.0, 0.8, 0.35) * 0.6, eq * 0.5);
        }

        // vyhladenie okraja disku
        float edge = clamp(sd / sdFw, 0.0, 1.0);
        vec3 bg = stars;
        col = mix(bg, col, edge);
    } else {
        col = stars;
    }

    // Atmosfera (povrch aj lem okolo disku)
    if (uAtmo_On == 1) {
        vec3 tr;
        vec3 inscat = atmosphere(ro, rd, hit ? tHit : 1e9, sun, tr);
        if (hit) {
            // v strede disku len jemny opar, pri okraji plny (hlbka)
            float vc = clamp(dot(n, -rd), 0.0, 1.0);
            float w = mix(0.28, 1.0, pow(1.0 - vc, 1.4));
            inscat *= w;
            tr = mix(vec3(1.0), tr, w);
        }
        col = col * tr + inscat;
    }

    bool bad = any(isnan(col)) || any(isinf(col));
    if (uDebug == 4) { fragColor = bad ? vec4(1.0, 0.0, 0.0, 1.0) : vec4(pow(tonemap(max(col, vec3(0.0))), vec3(1.0 / 2.2)), 1.0); return; }
    if (bad) col = vec3(0.0);
    fragColor = vec4(pow(tonemap(max(col, vec3(0.0))), vec3(1.0 / 2.2)), 1.0);
}
