# reversiform
リバーシアルゴリズムをC#で実装

## Description
リバーシのアルゴリズムをC#で実装したプロジェクトです。

## Usage
### Download
次のリリース以降、Releases ページ (https://github.com/yuta-yoshinaga/reversiform/releases) に付く zip を展開して、`ReversiForm.exe` を実行してください。Windows と .NET Framework 4.6.1 以降が必要です。署名がないため、Windows の警告が出たり、起動がブロックされたりすることがあります。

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