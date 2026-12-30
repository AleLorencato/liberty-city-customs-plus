# Liberty City Customs+ (v2.0)

Mod unificado de tunagem + **sistema completo de veículos pessoais estilo GTA V** para GTA IV, escrito **100% em IV-SDK .NET puro** (sem `ScriptHookDotNet` e sem arquivos IPC em disco).

## Novidades da v2.0

- **5 slots de veículos pessoais por episódio** (`garage_IV.ini`, `garage_TLAD.ini`, `garage_TBoGT.ini`)
- **Persistência total ao fechar e reabrir o jogo**: salva e reaplica automaticamente **Turbo, Handling, Freios, Suspensão/Altura (`CWheel`), Nitro, Neon, Blindagem (pneus e carroceria), 4 canais de pintura, livery e extras (1–9)**
- **Mecânico LCC pelo celular (`555-0199`)** via `RegisterPhoneNumber` (**não desativa conquistas!**) — ou tecla rápida **`F6`**
- **Entrega direta na rua** perto de você, com blip azul claro no mapa
- **Seguro anti-perda**: se o carro explodir ou cair na água, basta acionar o seguro no menu do Mecânico (`555-0199` / `F6`). Se deixar na rua e fechar o jogo, ele volta automaticamente para **`NA GARAGEM`**
- **Auto-spawn na safehouse**: salve a vaga exata estacionando nas faixas amarelas e usando **`Definir vaga da safehouse aqui`** — o carro principal (`*`) aparece lá automaticamente ao carregar o save
- **Confirmação dupla** antes de substituir ou remover qualquer veículo salvo (protege carros raros como o **Sultan RS**)
- **Auto-sync**: qualquer upgrade comprado na garagem em um veículo salvo atualiza o arquivo na hora
- **`FreeMode=true`** mantido no `.ini` (tudo grátis até ajustarmos os preços finais)

## Como compilar e instalar

No PowerShell:

```powershell
& "d:\programacao\mod_gta_4\LibertyCityCustomsPlus\build.ps1"
Copy-Item -Force "d:\programacao\mod_gta_4\LibertyCityCustomsPlus\dist\IVSDKDotNet\scripts\LibertyCityCustomsPlus.ivsdk.dll" "D:\SteamLibrary\steamapps\common\Grand Theft Auto IV\GTAIV\IVSDKDotNet\scripts\LibertyCityCustomsPlus.ivsdk.dll"
Copy-Item -Force "d:\programacao\mod_gta_4\LibertyCityCustomsPlus\dist\IVSDKDotNet\scripts\LibertyCityCustomsPlus.ini" "D:\SteamLibrary\steamapps\common\Grand Theft Auto IV\GTAIV\IVSDKDotNet\scripts\LibertyCityCustomsPlus.ini"
```

## Controles padrão (editáveis no `.ini`)

- **Entrar na garagem LCC:** `E` ou `X` (Xbox) / Quadrado (PlayStation)
- **Menu do Mecânico LCC (fora da garagem):** ligar para **`555-0199`** no celular ou apertar **`F6`**
- **Navegar:** `W / S` ou D-Pad / Analógico esquerdo
- **Filtrar cores / ajustar luz:** `A / D` ou Esquerda / Direita
- **Confirmar / Comprar:** `E` / `Enter` ou `A` (Cruz)
- **Voltar / Fechar:** `Q` / `Backspace` / `Esc` ou `B` (Círculo)
- **Câmera na garagem:** botão direito/central do mouse + mover (ou Analógico direito) | Zoom: scroll ou `LT / RT`
- **Nitro (fora da garagem):** segurar `Shift Esquerdo` ou `L3` (clicar analógico esquerdo)
- **Ligar/desligar Neon:** `N` ou `R3` (clicar analógico direito)
