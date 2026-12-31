# reversiform
リバーシアルゴリズムをC#で実装

## Description
リバーシのアルゴリズムをC#で実装したプロジェクトです。

## Usage
### Download
[Releases](https://github.com/yuta-yoshinaga/reversiform/releases) から `ReversiForm-Setup-X.Y.Z.exe` または zip を選べます。インストーラーは管理者権限なしで自分のユーザーだけにインストールされ、アプリ一覧から削除できます。削除後も設定は残ります。zip は展開して `ReversiForm.exe` を実行してください。Windows と .NET Framework 4.6.1 以降が必要です。署名がないため SmartScreen の警告が出たら、「詳細情報」→「実行」を選んでください。`.sha256` ファイルでダウンロードしたファイルを確認できます。

### Install
```sh
git clone https://github.com/yuta-yoshinaga/reversiform.git
cd reversiform
```

### Test
Docker または .NET SDK 10 が必要です。`bash scripts/lint.sh` でアプリと試験プロジェクトをビルドし、`bash scripts/test.sh` で Model の xUnit 試験を実行します。

### Deploy
[API Document](https://yuta-yoshinaga.github.io/reversiform/)

## Future Releases
TensorFlowを使って、AIの更新がしたい。

## Contribution
1. Fork it  
2. Create your feature branch  
3. Commit your changes  
4. Push to the branch  
5. Create new Pull Request

## License
[MIT](LICENSE)