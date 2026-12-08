# Memórias Tecidas — Jaguaruana: Entre Memórias e Lendas

**Memórias Tecidas** é um jogo 2D de aventura e exploração, com vista de cima (top-down), que se passa em Jaguaruana, no Ceará, a Terra da Rede. O jogador controla Neto, um jovem explorador que chega à cidade para ouvir os moradores e as figuras históricas e, a cada encontro, tece a sua própria rede de memórias.

A proposta de Memórias Tecidas é instigar a curiosidade e despertar o interesse pela história e pela cultura da nossa cidade, conhecendo-a por meio das pessoas encontradas no jogo. O jogador ouve moradores e figuras históricas, visita os lugares onde essas histórias aconteceram e participa do que faz a cidade ser o que é hoje.

## Como instalar e jogar

### Requisitos

- Windows 10 ou 11, 64 bits
- Teclado e mouse, ou um controle

### Instalação

1. Baixe o arquivo `MemoriasTecidas.rar` na aba **Releases** deste repositório.
2. Extraia o arquivo. No Windows 11, clique com o botão direito e escolha **Extrair tudo**. No Windows 10, use um programa gratuito como o [7-Zip](https://www.7-zip.org) ou o WinRAR.
3. Abra a pasta extraída e dê dois cliques em `MemoriasTecidas.exe`.

Deixe a pasta `MemoriasTecidas_Data` e os outros arquivos sempre junto do executável. Se o Windows mostrar o aviso "O Windows protegeu o computador", clique em **Mais informações** e depois em **Executar assim mesmo**.

O progresso é salvo sozinho nos encontros, ao trocar de lugar e a cada 30 segundos. Na tela inicial, **Continuar de onde parei** retoma a jornada.

### Controles

| Ação | Teclado e mouse | Controle |
|---|---|---|
| Caminhar | WASD ou setas | Analógico esquerdo ou direcional |
| Correr | Shift | RT ou L3 |
| Conversar, interagir, subir e descer da bicicleta | E ou Enter | A |
| Mapa, bolsa e caderno | M, B (ou I) e J | View, LB e Y |
| Voltar ou pausar | Esc | B ou Start |
| Voltar ao caminho seguro | R | R3 |
| Aproximar ou afastar a câmera | Roda do mouse, + e − | Analógico direito |
| Golpear, nas lutas | Clique ou Espaço | X |
| Escutar (segure) | L | LT |
| Lanterna, à noite | F | RB |
| Mostrar ou ocultar a interface | F1 | — |

## Como abrir o projeto no Unity

Para quem quer estudar ou modificar o jogo:

1. Instale o [Git LFS](https://git-lfs.com). As artes, os sons e as músicas do projeto ficam no LFS e não vêm sem ele.
2. Clone o repositório:

   ```
   git lfs install
   git clone https://github.com/NetoOliveiraADS/MemoriasTecidas.git
   ```

3. No **Unity Hub**, instale o Unity **6000.3.25f1** (Unity 6) com o módulo **Windows Build Support**.
4. Em **Add > Add project from disk**, escolha a pasta clonada. A primeira abertura demora, porque o Unity importa todos os arquivos.
5. Abra a cena `Assets/MemoriasTecidas/Cenas/Jaguaruana.unity` e aperte **Play**.

Para gerar o jogo para Windows, use o menu **Memorias Tecidas > Gerar build do Windows**. O executável sai em `Builds/Windows`, com um `LEIA-ME.txt` ao lado.

## Documentação

O **Game Design Document (GDD)** completo do jogo, com a história, os personagens, as mecânicas, as telas, a direção artística e o planejamento, está em [Docs/GDD - Memórias Tecidas.pdf](Docs/GDD%20-%20Mem%C3%B3rias%20Tecidas.pdf).

## Equipe

- Francisca Isabele da Silva Pinheiro
- Genivaldo Marques de Oliveira Neto
- Natalia Beatryz Silva Carneiro

**Professor orientador:** Daniel Diego Lacerda Cirilo

IFCE — Campus Jaguaruana · Análise e Desenvolvimento de Sistemas · 2026