# unVItect

Лаунчер, установщик и оптимизация GTA VI (Xbox Series -> PC).  
**Основан на [Foxhound](https://github.com/readmet3xt-lab/foxhound) и [VIctory](https://github.com/Marvisak/VIctory).**

> В репозитории и релизах **нет файлов игры**. Используйте собственную копию игры.

## Скачать и установить

- **Для новичков (1 клик):** скачайте [`unVItect-Setup.exe`](https://github.com/rxrevrxrev-maker/UnVItect-Foxhound/releases/latest/download/unVItect-Setup.exe) (файл есть и в корне репозитория, и в разделе **Releases**).  
  Установщик сам скачает `unVItect.exe` + оптимизированный `victory.exe`, установит VC++ Runtime, D3D12 Agility SDK (для Windows 10), DLSS / FSR SDK и создаст ярлык на рабочем столе.
- **Портативная версия:** скачайте [`unvitect-windows-x64.zip`](https://github.com/rxrevrxrev-maker/UnVItect-Foxhound/releases/latest/download/unvitect-windows-x64.zip) из **Releases**, распакуйте в одну папку и запустите `unVItect.exe`.

## Что сделано

- **Шейдеры:** ускоренная математика `VICTORY_LEGACY_MUL=data`, `memory_uniform` для `s_load_dword*`, битовая маска `MEMORY_FAULTS`, восстановление `wave64`-шейдеров, многопоточная трансляция и быстрый прогрев `warm --used`.
- **Память и CPU:** балансировка VRAM/RAM для карт 6–8 ГБ и ПК с 16 ГБ ОЗУ, масштабирование потоков под AMD Ryzen / Intel, поддержка нативного `1920×1080` (`MIN_SCANOUT_BYTES`).
- **Лаунчер `unVItect`:** вкладка автоустановки зависимостей (VC++, D3D12, Streamline DLSS, FidelityFX FSR, Rust/Python/MSVC), режим `UnVItect Turbo` и логи в реальном времени.

## Лицензия

**GPL-3.0-or-later** — см. [LICENSE](LICENSE) и [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md).
