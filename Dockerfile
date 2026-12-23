# === このファイルについて ===
# Renderなどのオンラインホスティング環境にASP.NET Coreアプリをデプロイするための
# Dockerイメージ定義。マルチステージビルドを使い、
# 1段階目(build)でビルドだけ行い、2段階目(runtime)には実行に必要な成果物だけをコピーする
# （SDK一式を含まない軽量なイメージにして、起動を速くするため）。
# onlineブランチ専用（dev/mainのローカルSQLite版では使わない）。

# ---- ビルド用ステージ ----
# .NET 10 SDK（コンパイラ等ビルドに必要なもの一式）を含むイメージを使う
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# csprojだけ先にコピーしてrestore（NuGetパッケージ復元）することで、
# ソースコードだけを変更した再ビルド時にrestoreをキャッシュから再利用できるようにする
COPY src/ProjectDecember.Api/ProjectDecember.Api.csproj src/ProjectDecember.Api/
RUN dotnet restore src/ProjectDecember.Api/ProjectDecember.Api.csproj

# 残り全部のソースをコピーしてリリースビルド
COPY src/ProjectDecember.Api/ src/ProjectDecember.Api/
RUN dotnet publish src/ProjectDecember.Api/ProjectDecember.Api.csproj -c Release -o /app/publish --no-restore

# ---- 実行用ステージ ----
# SDKではなくランタイムのみを含む軽量イメージを使う（本番実行にSDKは不要なため）
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish .

# RenderはPORT環境変数でリッスンすべきポート番号を渡してくる（起動するたびに変わりうる）。
# ENV命令では環境変数の展開ができないため、起動コマンド側（shell形式）で
# $PORT を展開してASPNETCORE_URLSに設定してからdotnetを起動する
EXPOSE 8080
ENTRYPOINT ASPNETCORE_URLS=http://+:$PORT dotnet ProjectDecember.Api.dll
