
import { useEffect, useState, type ReactNode } from "react";
import * as signalR from "@microsoft/signalr";
import "./App.css";

type User = {
  id: number;
  name: string;
};

type MentionMessage = {
  id: number;
  text: string;
  userName: string;
};

type ReadUser = {
  id: number;
  name: string;
  readAt: string;
};

type Message = {
  id: number;
  roomId: number;
  userId: number;
  userName: string;
  text: string;
  createdAt: string;
  mentionMessageId: number | null;
  mentionMessage: MentionMessage | null;
  readUsers: ReadUser[];
};

const API_URL = "/api";
const HUB_URL = "/chatHub";

function App() {
  const [users, setUsers] = useState<User[]>([]);
  const [selectedUser, setSelectedUser] = useState<User | null>(null);
  const [messages, setMessages] = useState<Message[]>([]);
  const [text, setText] = useState("");
  const [mentionMessageId, setMentionMessageId] = useState<number | null>(
    null
  );

  // 利用者一覧取得
  useEffect(() => {
    fetch(`${API_URL}/users`)
      .then((response) => {
        if (!response.ok) {
          throw new Error("利用者一覧の取得に失敗しました");
        }

        return response.json();
      })
      .then((data: User[]) => {
        setUsers(data);
      })
      .catch((error) => {
        console.error(error);
      });
  }, []);

  // 入室時にメッセージ一覧を取得
  useEffect(() => {
    if (selectedUser === null) {
      return;
    }

    fetch(`${API_URL}/messages?roomId=1`)
      .then((response) => {
        if (!response.ok) {
          throw new Error("メッセージ取得に失敗しました");
        }

        return response.json();
      })
      .then((data: Message[]) => {
        // 新しいメッセージを上に表示
        const sortedMessages = [...data].sort(
          (a, b) =>
            new Date(b.createdAt).getTime() -
            new Date(a.createdAt).getTime()
        );

        setMessages(sortedMessages);
      })
      .catch((error) => {
        console.error(error);
      });
  }, [selectedUser]);

  // SignalR接続
  useEffect(() => {
    if (selectedUser === null) {
      return;
    }

    const connection = new signalR.HubConnectionBuilder()
      .withUrl(HUB_URL)
      .withAutomaticReconnect()
      .build();

    // 新しいメッセージを受信
    connection.on("ReceiveMessage", (message: Message) => {
      setMessages((current) => {
        if (current.some((m) => m.id === message.id)) {
          return current;
        }

        // 新しいメッセージを一番上に追加
        return [message, ...current];
      });
    });

    // 既読情報を受信
    connection.on(
      "MessageRead",
      (messageId: number, readUsers: ReadUser[]) => {
        setMessages((current) =>
          current.map((message) =>
            message.id === messageId
              ? {
                  ...message,
                  readUsers,
                }
              : message
          )
        );
      }
    );

    connection
      .start()
      .then(() => {
        console.log("SignalR connected");
      })
      .catch((error) => {
        console.error("SignalR connection error:", error);
      });

    return () => {
      connection.stop();
    };
  }, [selectedUser]);

  // メッセージが表示されたら既読登録
  useEffect(() => {
    if (selectedUser === null) {
      return;
    }

    const unreadMessages = messages.filter(
      (message) =>
        message.userId !== selectedUser.id &&
        !message.readUsers.some(
          (readUser) => readUser.id === selectedUser.id
        )
    );

    unreadMessages.forEach((message) => {
      fetch(`${API_URL}/messages/${message.id}/read`, {
        method: "POST",
        headers: {
          "Content-Type": "application/json",
        },
        body: JSON.stringify({
          userId: selectedUser.id,
        }),
      })
        .then((response) => {
          if (!response.ok) {
            throw new Error(
              `既読登録に失敗しました: messageId=${message.id}`
            );
          }

          return response.json();
        })
        .then((readUsers: ReadUser[]) => {
          setMessages((current) =>
            current.map((currentMessage) =>
              currentMessage.id === message.id
                ? {
                    ...currentMessage,
                    readUsers,
                  }
                : currentMessage
            )
          );
        })
        .catch((error) => {
          console.error(error);
        });
    });
  }, [messages, selectedUser]);

  // メンション対象を選択
  const startMention = (messageId: number) => {
    setMentionMessageId(messageId);
  };

  // メッセージ送信
  const sendMessage = async () => {
    if (!text.trim() || selectedUser === null) {
      return;
    }

    const response = await fetch(`${API_URL}/messages`, {
      method: "POST",
      headers: {
        "Content-Type": "application/json",
      },
      body: JSON.stringify({
        roomId: 1,
        userId: selectedUser.id,
        text: text,
        mentionMessageId,
      }),
    });

    if (!response.ok) {
      console.error("メッセージ送信に失敗しました");
      return;
    }

    setText("");
    setMentionMessageId(null);
  };

  // Windowsファイルパスをリンク化
  const renderMessageText = (messageText: string): ReactNode => {
    /*
     * 対応する形式
     *
     * Z:\全社共有\新山\職員ページ.txt
     *
     * "Z:\全社共有\新山\職員ページ.txt"
     *
     * C:\Users\test\Documents\sample.xlsx
     *
     * \\192.168.130.182\karte_image\0新しいフォルダー (2)\Drag.csv
     *
     * \\192.168.130.182\scan\...
     *
     * \\192.168.130.182\shiro共有\...
     *
     * リンクをクリックすると
     *
     * /api/files/download?path=...
     *
     * をCompanyChatサーバーへ要求する。
     *
     * サーバー側がファイルを読み込み、
     * ブラウザへダウンロードする。
     */

    const windowsPathPattern =
      /"?(?:[A-Za-z]:\\(?:[^\\/:*?"<>|\r\n]+\\)*[^\\/:*?"<>|\r\n]+|\\\\[^\\/:*?"<>|\r\n]+\\(?:[^\\/:*?"<>|\r\n]+\\)*[^\\/:*?"<>|\r\n]+)"?/g;

    const matches = messageText.match(windowsPathPattern);

    if (!matches) {
      return messageText;
    }

    const result: ReactNode[] = [];
    let lastIndex = 0;

    matches.forEach((rawMatch, index) => {
      const matchIndex = messageText.indexOf(rawMatch, lastIndex);

      if (matchIndex === -1) {
        return;
      }

      // ファイルパスの前にある通常文字
      if (matchIndex > lastIndex) {
        result.push(
          <span key={`text-${index}`}>
            {messageText.substring(lastIndex, matchIndex)}
          </span>
        );
      }

      // 前後のダブルクォーテーションを除去
      const filePath = rawMatch.trim().replace(/^"+|"+$/g, "");

      // CompanyChatのダウンロードAPIへ渡す
      const fileUrl =
        `${API_URL}/files/download?path=` +
        encodeURIComponent(filePath);

      result.push(
        <a
          key={`file-${index}`}
          className="file-link"
          href={fileUrl}
          download
          onClick={(event) => {
            event.stopPropagation();
          }}
        >
          {filePath}
        </a>
      );

      lastIndex = matchIndex + rawMatch.length;
    });

    // 最後に残った通常文字
    if (lastIndex < messageText.length) {
      result.push(
        <span key="text-last">
          {messageText.substring(lastIndex)}
        </span>
      );
    }

    return result;
  };

  // 日時表示（日本時間）
  const formatDateTime = (dateString: string) => {
    // UTCを示すZ、またはタイムゾーンオフセットがない場合は
    // UTCとして扱う。
    const normalizedDate =
      dateString.endsWith("Z") ||
      /[+-]\d{2}:\d{2}$/.test(dateString)
        ? dateString
        : `${dateString}Z`;

    const date = new Date(normalizedDate);

    return new Intl.DateTimeFormat("ja-JP", {
      timeZone: "Asia/Tokyo",
      year: "numeric",
      month: "2-digit",
      day: "2-digit",
      hour: "2-digit",
      minute: "2-digit",
    }).format(date);
  };

  // 利用者選択画面
  if (selectedUser === null) {
    return (
      <div className="login-screen">
        <div className="login-box">
          <h1>事務Chat</h1>

          <p>利用者を選択してください</p>

          <div className="user-list">
            {users.map((user) => (
              <button
                key={user.id}
                onClick={() => setSelectedUser(user)}
              >
                {user.name}
              </button>
            ))}
          </div>
        </div>
      </div>
    );
  }

  return (
    <div className="chat-screen">
      <header className="chat-header">
        <div>
          <h1>事務Chat</h1>

          <span>{selectedUser.name}として入室中</span>
        </div>

        <button onClick={() => setSelectedUser(null)}>
          退出
        </button>
      </header>

      <main className="message-list">
        {messages.map((message) => (
          <div
            key={message.id}
            className={
              message.userId === selectedUser.id
                ? "message own-message"
                : "message"
            }
          >
            <div className="message-user">
              {message.userName}
            </div>

            {message.mentionMessage && (
              <div className="mention-reference">
                <div className="mention-user">
                  {message.mentionMessage.userName}
                </div>

                <div className="mention-text">
                  {message.mentionMessage.text}
                </div>
              </div>
            )}

            <div className="message-text">
              {renderMessageText(message.text)}
            </div>

            {message.readUsers.length > 0 && (
              <div className="read-users">
                既読：{" "}
                {message.readUsers
                  .map((readUser) => readUser.name)
                  .join("・")}
              </div>
            )}

            <div className="message-date">
              {formatDateTime(message.createdAt)}
            </div>

            <button
              className="mention-button"
              onClick={() => startMention(message.id)}
            >
              メンション
            </button>
          </div>
        ))}
      </main>

      <footer className="message-input-area">
        {mentionMessageId !== null && (
          <div className="mention-status">
            メッセージ #{mentionMessageId} にメンション中

            <button
              onClick={() => setMentionMessageId(null)}
            >
              ×
            </button>
          </div>
        )}

        <div className="message-input">
          <textarea
            value={text}
            onChange={(event) => setText(event.target.value)}
            onKeyDown={(event) => {
              if (event.key === "Enter" && event.ctrlKey) {
                event.preventDefault();
                sendMessage();
              }
            }}
            placeholder="メッセージを入力..."
            rows={3}
          />

          <button onClick={sendMessage}>
            送信
          </button>
        </div>
      </footer>
    </div>
  );
}

export default App;
