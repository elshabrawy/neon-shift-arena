const { MsEdgeTTS, OUTPUT_FORMAT } = require("msedge-tts");
const fs = require("fs"), path = require("path");
const out = process.argv[2];
const lines = {
  chroma: ["Chroma burst!", "انفجار لوني!"],
  prism: ["Prism burst!", "انفجار المنشور!"],
  onbeat: ["On beat!", "مع الإيقاع!"],
  combo: ["Combo!", "كومبو!"],
  overdrive: ["Overdrive!", "الشحن الأقصى!"],
  sudden: ["Sudden death!", "الموت المفاجئ!"],
  paint: ["Paint combo!", "ضربة ألوان!"],
  win: ["You win!", "لقد فزت!"],
  lose: ["Game over!", "انتهت اللعبة!"],
  go: ["Ready... GO!", "استعد... انطلق!"],
  shield: ["Shield!", "درع!"],
  danger: ["Danger!", "خطر!"],
  bomb: ["Boom!", "بووم!"],
  level: ["Level clear!", "المرحلة اكتملت!"],
};
const voices = { en: "en-US-GuyNeural", ar: "ar-EG-ShakirNeural" };
(async () => {
  for (const [lang, voice] of Object.entries(voices)) {
    const dir = path.join(out, lang); fs.mkdirSync(dir, { recursive: true });
    for (const [key, pair] of Object.entries(lines)) {
      const text = pair[lang === "ar" ? 1 : 0];
      const tts = new MsEdgeTTS();
      await tts.setMetadata(voice, OUTPUT_FORMAT.AUDIO_24KHZ_96KBITRATE_MONO_MP3);
      const tmp = fs.mkdtempSync(path.join(require("os").tmpdir(), "ns-"));
      const { audioFilePath } = await tts.toFile(tmp, text, { rate: "+12%", pitch: "+4Hz", volume: "+0%" });
      fs.copyFileSync(audioFilePath, path.join(dir, key + ".mp3"));
      tts.close?.();
      process.stdout.write(`${lang}/${key} `);
    }
  }
  console.log("\ndone");
})().catch(e => { console.error("FAIL", e); process.exit(1); });
