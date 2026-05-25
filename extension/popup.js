const HOST_NAME = "com.example.open_current_tab_in_chrome_profile";

const currentUrlElement = document.getElementById("currentUrl");
const profileSelect = document.getElementById("profileSelect");
const closeOriginalCheckbox = document.getElementById("closeOriginal");
const openButton = document.getElementById("openButton");
const optionsButton = document.getElementById("optionsButton");
const statusElement = document.getElementById("status");

let activeTab = null;

function setStatus(message, isError = false) {
  statusElement.textContent = message;
  statusElement.classList.toggle("error", isError);
}

function getStoredProfiles() {
  return new Promise((resolve) => {
    chrome.storage.sync.get({ profiles: [] }, ({ profiles }) => {
      resolve(Array.isArray(profiles) ? profiles : []);
    });
  });
}

function getActiveTab() {
  return new Promise((resolve) => {
    chrome.tabs.query({ active: true, currentWindow: true }, ([tab]) => {
      resolve(tab || null);
    });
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

function removeTab(tabId) {
  return new Promise((resolve, reject) => {
    chrome.tabs.remove(tabId, () => {
      const error = chrome.runtime.lastError;
      if (error) {
        reject(new Error(error.message));
        return;
      }
      resolve();
    });
  });
}

function isOpenableUrl(url) {
  return /^https?:\/\//i.test(url);
}

async function loadPopup() {
  activeTab = await getActiveTab();

  if (!activeTab?.url) {
    currentUrlElement.textContent = "No active tab URL found.";
    openButton.disabled = true;
    return;
  }

  currentUrlElement.textContent = activeTab.url;

  if (!isOpenableUrl(activeTab.url)) {
    setStatus("Only http and https tabs can be opened in another profile.", true);
    openButton.disabled = true;
    return;
  }

  const profiles = await getStoredProfiles();
  profileSelect.replaceChildren(
    ...profiles.map((profile, index) => {
      const option = document.createElement("option");
      option.value = String(index);
      option.textContent = `${profile.name} (${profile.profileDirectory})`;
      return option;
    }),
  );

  if (profiles.length === 0) {
    setStatus("Add at least one profile in options.", true);
    openButton.disabled = true;
  }
}

openButton.addEventListener("click", async () => {
  setStatus("");
  openButton.disabled = true;

  try {
    const profiles = await getStoredProfiles();
    const profile = profiles[Number(profileSelect.value)];

    if (!profile) {
      throw new Error("Select a profile first.");
    }

    await sendNativeMessage({
      url: activeTab.url,
      profileDirectory: profile.profileDirectory,
    });

    if (closeOriginalCheckbox.checked && activeTab.id !== undefined) {
      await removeTab(activeTab.id);
    } else {
      setStatus("Opened in selected profile.");
      openButton.disabled = false;
    }
  } catch (error) {
    setStatus(error.message, true);
    openButton.disabled = false;
  }
});

optionsButton.addEventListener("click", () => {
  chrome.runtime.openOptionsPage();
});

loadPopup();
