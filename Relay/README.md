# 自建联机中转

.11-online.7 起，请同时部署 hostauth.py 和管理命令，安装 python3-cryptography。参阅[房主授权管理](房主授权管理.md)。兼容模式默认开启，旧版可免授权建房。

Python 3.12 标准库，使用 systemd 管理。服务以动态低权限用户运行，TCP 443 使用带证书指纹校验的 TLS 二进制协议。没有网页或管理端。服务私钥只保存在服务器的 /etc/simulant-relay/key.pem，证书为同目录 server.pem。按[构建说明](../构建说明.md)将连接配置私发给玩家，或在内部构建时注入配置。更换证书时同步更新客户端。

- 服务位置为 /opt/simulant-relay/relay.py，单元文件位于 /etc/systemd/system/simulant-relay.service。
- 通过 systemctl status simulant-relay 和 journalctl -u simulant-relay 检查状态。更新前先检查是否有正在练习的连接，重启会清空全部房间。
- 连接使用 SMR1 握手。房间码为随机六位数字，持码可加入。房间最多 8 人，预设、版本和共享选项必须一致。仅房主能开始和结算。断线取消本轮，房主断线关闭房间，不自动重连。
- 服务端每 40 毫秒合并一次同房间的最新坐标。测试阶段同时最多 8 间、24 人，每个 IP 最多同时 12 条连接、每分钟 24 次建连尝试。单局上限 2 小时，等待准备 45 秒，闲置房间 30 分钟回收。仅在内存中维持状态。
- 只需为游戏中转允许 TCP 443 入站，尽量按队友来源地址限制。不要更改 SSH 规则。客户端运行 tools/TestDsrOnline.ps1 时可加 -Cloud 直接验证六位码公网建房、转场与取消，使用 -TunnelPort 仅表示经本机转发测试。
