# Navy Night: Roman Urdu guide

[English README](README.md)

![Navy Night settings](assets/screenshot.png)

## Lagane ka tareeqa

### 1. Windows ko dark mode mein karein

1. **Settings > Personalization > Colors** kholein.
2. **Choose your mode** mein **Dark** chunein.

Yeh qadam zaroori hai. Navy mode kaale ko navy banata hai, is liye light mode wali white windows navy nahi, halki grey nazar aayengi.

### 2. Navy accent lagayein (marzi ho to)

1. Usi page par **Accent color** ko **Manual** karein.
2. **Custom colors > View colors > More** kholein aur `#26324E` likhein, phir **Done**.
3. Neeche **Show accent color on Start and taskbar** aur **on title bars and windows borders** on karein.

App on ho to accent thora halka dikhega (taqreeban `#3C465E`), kyunke effect us par bhi lagta hai.

### 3. App chalayein

1. `NavyNight.exe` ko kisi mustaqil folder mein rakhein aur double-click karein.
2. Taskbar ke kone mein chaand ka icon aayega. Na dikhe to **^** par click karein aur icon ko bahar kheench lein.

| Kaam | Tareeqa |
| --- | --- |
| On/off | Chaand par click, ya `Ctrl+Alt+Shift+N` (Settings se badla ja sakta hai) |
| Menu: rang, saamne wali app ka mode | Chaand par right-click |
| Emergency: rang foran normal | `Ctrl+Alt+Shift+R` |
| Windows ke saath start | Settings > **Evening and shortcuts** > **Start with Windows** |

### Har app ka apna mode

Settings > **Apps** mein app add karein aur mode chunein:

| Mode | Kis ke liye |
| --- | --- |
| **Navy** | Aam apps jo dark mode mein hain. List mein na ho to yehi lagta hai |
| **Dim + warm** | Jo pehle se navy hain: VS Code, Chrome (extension ke saath) |
| **Invert** | Sirf light mode wali apps, ya Word ka white page |
| **Off** | Photos aur video: asal rang |

VS Code, Chrome, VLC, Photos, Photoshop aur Media Player pehle se list mein hain.

## Hatane ka tareeqa

1. Settings > **Evening and shortcuts** > **Remove from this PC** dabayein. Rang normal ho jate hain, aur startup entry aur settings mit jati hain.
2. `NavyNight.exe` delete kar dein.
3. Dark mode ya accent badla tha to **Settings > Personalization > Colors** se wapas kar lein.

App na khule to haath se: Task Manager mein `NavyNight` band karein, `%APPDATA%\NavyNight` folder delete karein, aur registry mein `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` se `NavyNight` hata dein. App in ke ilawa kahin kuch nahi likhti.

---

## Limits

- **Poori screen par ek hi asar.** Do apps saath khuli hon to dono par saamne wali app ka mode lagta hai. Misal: VLC saamne ho to peeche ki File Explorer bhi asal rangon mein hogi.
- **Navy se gehra kuch nahi ban sakta.** Dark mode ka grey `#202020` navy mode mein `#383D45` banta hai, yani `#282C34` se thora halka.
- **Photos aur video** ke rang navy mode mein badalte hain. Player ko **Off** par rakhein. Browser ki video ke liye alag mode mumkin nahi, kyunke app poore Chrome ko ek app samajhti hai.
- **Screenshots** ka daromadar tareeqe par hai:

  | Tareeqa | Rang |
  | --- | --- |
  | `Win+PrtScn`, GDI, DXGI desktop duplication | Badle hue |
  | Windows Graphics Capture, PrintWindow | Asal |

  Asal rang chahiye hon to pehle `Ctrl+Alt+Shift+N` se off kar lein.
- **Doosri color app** (jaise NegativeScreen) pehle se chal rahi ho to Windows control usi ke paas rakhta hai. Navy Night message deti hai, aur us app ke band hone ke 30 second ke andar rang wapas laga deti hai.
- **Night light** ke saath warmth dugni ho jati hai, is liye ek hi istemal karein. App bata deti hai.
- **HDR aur do monitors** asal hardware par test nahi hue.

## Test results

Windows 11 Pro 25H2, ek 1920x1080 screen, Intel UHD 620. Rang screen ke asal pixels se parhe gaye.

| Check | Nateeja |
| --- | --- |
| Kaala / safed | Bilkul `#282C34` / `#ABB2BF` |
| VS Code | `#282C34` waisa hi raha |
| VLC video | Laal, hara, neela waise hi rahe |
| Explorer, Settings, WhatsApp | Navy aur Invert dono hisab ke mutabiq (light mode mein naape gaye) |
| App switch | Naram fade, ulti jhapak nahi |
| Zabardasti band (kill) | Rang khud normal |
| App freeze | Emergency shortcut phir bhi kaam karta hai |
| Magnifier, Color filters, Night light | Hamari matrix qaim rahi, app ne message diya |

