# reversiform

[![CI](https://github.com/yuta-yoshinaga/reversiform/actions/workflows/ci.yml/badge.svg?branch=develop)](https://github.com/yuta-yoshinaga/reversiform/actions/workflows/ci.yml)
[![Release](https://img.shields.io/github/v/release/yuta-yoshinaga/reversiform)](https://github.com/yuta-yoshinaga/reversiform/releases)
[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE)

Windows で遊べるリバーシです。C# と Windows Forms で作っています。

**[アプリをダウンロード](https://github.com/yuta-yoshinaga/reversiform/releases/latest)**（Windows 10・11 の 64 ビット版）

<img src=".github/images/board.png" alt="対局中の画面" width="480">

## できること

- 黒と白の 2 色で対戦します。CPU との対戦と、2 人での対戦ができます
- CPU の強さは 4 段階です。「やや強い」と「強い」は相手の返し手を先読みし、終盤は最後まで読み切ります
- 盤の大きさ (6×6 から 20×20)、コマと盤の色、画面のテーマを選べます
- 待った (`UNDO`)、棋譜、最後に置いたコマの印があります
- CPU との戦績を強さごとに数えます。待ったを使った対局は数えません
- 途中で閉じても、次に起動したときに続きから始められます
- 新しい版が出ると知らせ、選べばアプリが自分で入れ替わります

### キーボード操作

| キー | 動作 |
| --- | --- |
| 矢印キー | マスを選ぶ |
| Enter、Space | 選んだマスに置く |
| Esc | マスの選択をやめる |
| Ctrl+Z | 待った |
| F2 | 新しい対局 |

## アプリの入れ方

[Releases](https://github.com/yuta-yoshinaga/reversiform/releases) から、次のどちらかをダウンロードしてください。必要な環境は 64 ビット版の Windows 10 または 11 です。.NET のインストールは不要です。32 ビット版の Windows と Windows 7 / 8 では動きません。これらで使える最後の版は [1.2.2](https://github.com/yuta-yoshinaga/reversiform/releases/tag/1.2.2) です。

- **インストーラー** (`ReversiForm-Setup-X.Y.Z.exe`): 管理者権限なしで、自分のユーザーだけにインストールします。アプリ一覧から削除できます
- **zip** (`ReversiForm-X.Y.Z.zip`): インストールは不要です。展開して `ReversiForm.exe` を実行してください

署名がないため SmartScreen の警告が出ることがあります。その場合は「詳細情報」→「実行」を選んでください。ダウンロードしたファイルは、同じ名前の `.sha256` ファイルで確認できます。

設定、戦績、途中の対局は `C:\ProgramData\Y.Y Magic\ReversiForm` に保存します。アプリを削除しても残ります。

### 更新

起動時に 1 日 1 回 GitHub で最新リリースを確認し、新しい版があればお知らせします。「はい」を選ぶとダウンロード、検証、入れ替えを行い、アプリを開き直します。対局は続きから遊べます。自動で更新することはありません。SETTING の「更新」から「今すぐ確認」を使え、起動時の確認もオフにできます。zip 版はダウンロードページを開くだけです。対局や設定は送信しません。2.0.0 以前にはこの機能がないため、新しい版を一度手動でインストールしてください。

## 仕組み

| 場所 | 役割 |
|---|---|
| `ReversiForm/Model/` | ルール、CPU、設定、戦績、更新の確認。画面には依存しない |
| `ReversiForm/FormMain.cs` | 対局の画面 |
| `ReversiForm/SettingForm.cs` | 設定の画面 |
| `ReversiForm.Tests/` | `Model/` の試験 |
| `tools/UpdateTest/` | Windows で本物のアプリを操作する試験 |
| `installer/` | インストーラーの設定 |

クラスの説明は [API ドキュメント](https://yuta-yoshinaga.github.io/reversiform/) で読めます。`develop` にマージするたびに更新されます。

## ほかの版

同じリバーシを、ほかの言語でも作っています。

2 色のアプリ: [Electron（Windows・Mac・Linux）](https://github.com/yuta-yoshinaga/electron_reversi) ／ [WPF（Windows）](https://github.com/yuta-yoshinaga/reversiwpf)

4 色のアプリ: [Electron（Windows・Mac・Linux）](https://github.com/yuta-yoshinaga/electron_reversi4color) ／ [WPF（Windows）](https://github.com/yuta-yoshinaga/reversi4colorwpf) ／ [Windows Forms（Windows）](https://github.com/yuta-yoshinaga/reversi4colorform)

ブラウザで遊べる 2 色の版: [Go](https://github.com/yuta-yoshinaga/reversigo) ／ [Rust](https://github.com/yuta-yoshinaga/reversirust) ／ [Zig](https://github.com/yuta-yoshinaga/reversizig) ／ [Kotlin](https://github.com/yuta-yoshinaga/reversikotlin) ／ [Swift](https://github.com/yuta-yoshinaga/reversiswift) ／ [Haskell](https://github.com/yuta-yoshinaga/reversihaskell) ／ [Elixir](https://github.com/yuta-yoshinaga/reversielixir) ／ [Ruby](https://github.com/yuta-yoshinaga/reversiruby) ／ [PHP](https://github.com/yuta-yoshinaga/reversiphp) ／ [Python](https://github.com/yuta-yoshinaga/ReversiPython) ／ [Java](https://github.com/yuta-yoshinaga/reversijava) ／ [Spring Boot](https://github.com/yuta-yoshinaga/reversispring) ／ [Node.js](https://github.com/yuta-yoshinaga/reversinodejs) ／ [ASP.NET Core](https://github.com/yuta-yoshinaga/ReversiAspDotNetCore) ／ [C](https://github.com/yuta-yoshinaga/reversic) ／ [C++](https://github.com/yuta-yoshinaga/reversicplusplus) ／ [D](https://github.com/yuta-yoshinaga/reversid) ／ [Objective-C](https://github.com/yuta-yoshinaga/reversiobjectivec) ／ [COBOL](https://github.com/yuta-yoshinaga/reversicobol)

ブラウザで遊べる 4 色の版: [Java](https://github.com/yuta-yoshinaga/reversi4colorjava) ／ [PHP](https://github.com/yuta-yoshinaga/reversi4colorphp)

## 開発

```sh
git clone https://github.com/yuta-yoshinaga/reversiform.git
cd reversiform
```

Docker または .NET SDK 10 が必要です。

| コマンド | 内容 |
|---|---|
| `bash scripts/lint.sh` | アプリと試験のビルド。警告があれば失敗 |
| `bash scripts/test.sh` | `Model/` の試験 |

ほかのコマンドと開発の決まりは [CLAUDE.md](CLAUDE.md) にあります。変更は `develop` 向けの Pull Request で送ってください。

`master` にマージすると、アプリを添付した [Release](https://github.com/yuta-yoshinaga/reversiform/releases) が作られます。

## コントリビューション

コントリビューション歓迎です！手順は [CONTRIBUTING.md](CONTRIBUTING.md) を参照してください。

1. Fork する
2. `develop` からブランチを作る (`git switch -c feat/amazing-feature`)
3. コミットする (`git commit -m 'feat: add amazing feature'`)
4. push する (`git push origin feat/amazing-feature`)
5. `develop` へ Pull Request を送る

## ライセンス

[MIT](LICENSE)
