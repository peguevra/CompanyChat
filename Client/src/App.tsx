import { useEffect, useState } from "react";
import "./App.css";

type User = {
  id: number;
  name: string;
};

function App() {
  const [users, setUsers] = useState<User[]>([]);
  const [selectedUser, setSelectedUser] = useState<User | null>(null);

  useEffect(() => {
    fetch("http://localhost:5098/api/users")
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
      <h1>事務Chat</h1>
      <p>{selectedUser.name} として入室しています。</p>

      <button onClick={() => setSelectedUser(null)}>
        別の利用者で入室
      </button>
    </div>
  );
}

export default App;