import "@testing-library/jest-dom";

// jsdom connaît <dialog> mais pas ses méthodes. Absent des tests en environnement Node.
if (typeof HTMLDialogElement !== "undefined") {
  HTMLDialogElement.prototype.showModal = function showModal(this: HTMLDialogElement): void {
    this.open = true;
  };
  HTMLDialogElement.prototype.close = function close(this: HTMLDialogElement): void {
    this.open = false;
  };
}
