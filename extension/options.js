const HOST_NAME = "com.example.open_current_tab_in_chrome_profile";

const profilesElement = document.getElementById("profiles");
const importButton = document.getElementById("importButton");
const form = document.getElementById("profileForm");
const nameInput = document.getElementById("profileName");
const directoryInput = document.getElementById("profileDirectory");
const statusElement = document.getElementById("status");

function setStatus(message, isError = false) {
  statusElement.textContent = message;
  statusElement.classList.toggle("error", isError);
}

function getProfiles() {
  return new Promise((resolve) => {
    chrome.storage.sync.get({ profiles: [] }, ({ profiles }) => {
      resolve(Array.isArray(profiles) ? profiles : []);
    });
  });
}

function saveProfiles(profiles) {
  return new Promise((resolve) => {
    chrome.storage.sync.set({ profiles }, resolve);
  });
}

function sendNativeMessage(message) {
  return new Promise((resolve, reject) => {
    chrome.runtime.sendNativeMessage(HOST_NAME, message, (response) => {
      const error = chrome.runtime.lastError;
      if (error) {
        reject(new Error(error.message));
        return;
      }

      if (!response || response.ok !== true) {
        reject(new Error(response?.error || "Native host returned an unknown error."));
        return;
      }

      resolve(response);
    });
  });
}

function createProfileRow(profile, index) {
  const row = document.createElement("article");
  row.className = "profile-row";

  const text = document.createElement("div");
  const name = document.createElement("strong");
  name.textContent = profile.name;
  const directory = document.createElement("span");
  directory.textContent = profile.profileDirectory;
  text.append(name, directory);

  const removeButton = document.createElement("button");
  removeButton.type = "button";
  removeButton.className = "danger";
  removeButton.textContent = "Remove";
  removeButton.addEventListener("click", async () => {
    const profiles = await getProfiles();
    profiles.splice(index, 1);
    await saveProfiles(profiles);
    await renderProfiles();
    setStatus("Profile removed.");
  });

  row.append(text, removeButton);
  return row;
}

async function renderProfiles() {
  const profiles = await getProfiles();

  if (profiles.length === 0) {
    profilesElement.replaceChildren(Object.assign(document.createElement("p"), {
      className: "empty",
      textContent: "No profiles configured.",
    }));
    return;
  }

  profilesElement.replaceChildren(...profiles.map(createProfileRow));
}

form.addEventListener("submit", async (event) => {
  event.preventDefault();
  setStatus("");

  const name = nameInput.value.trim();
  const profileDirectory = directoryInput.value.trim();

  if (!name || !profileDirectory) {
    setStatus("Enter both display name and profile directory.", true);
    return;
  }

  const profiles = await getProfiles();
  profiles.push({ name, profileDirectory });
  await saveProfiles(profiles);

  form.reset();
  await renderProfiles();
  setStatus("Profile added.");
});

importButton.addEventListener("click", async () => {
  setStatus("");
  importButton.disabled = true;

  try {
    const response = await sendNativeMessage({ action: "listProfiles" });
    const importedProfiles = Array.isArray(response.profiles) ? response.profiles : [];
    const existingProfiles = await getProfiles();
    const profileMap = new Map();

    for (const profile of existingProfiles) {
      profileMap.set(profile.profileDirectory, profile);
    }

    for (const profile of importedProfiles) {
      if (profile?.name && profile?.profileDirectory) {
        profileMap.set(profile.profileDirectory, {
          name: profile.name,
          profileDirectory: profile.profileDirectory,
        });
      }
    }

    await saveProfiles([...profileMap.values()]);
    await renderProfiles();
    setStatus(`${importedProfiles.length} Chrome profiles imported.`);
  } catch (error) {
    setStatus(error.message, true);
  } finally {
    importButton.disabled = false;
  }
});

renderProfiles();
