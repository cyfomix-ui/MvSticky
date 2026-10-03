const KEY='mvsticky.canonical-drive-root.v1'
interface State{rootId:string;manifestFileId:string;selectionReason:string}
let state:State=(()=>{try{return JSON.parse(localStorage.getItem(KEY)||'null')||{rootId:'',manifestFileId:'',selectionReason:'unresolved'}}catch{return{rootId:'',manifestFileId:'',selectionReason:'unresolved'}}})()
export function setCanonicalDriveRoot(rootId:string,manifestFileId='',selectionReason='authoritative-root'){state={rootId,manifestFileId,selectionReason};try{localStorage.setItem(KEY,JSON.stringify(state))}catch{}}
export function getCanonicalDriveRoot(){return state}
export function clearCanonicalDriveRoot(){state={rootId:'',manifestFileId:'',selectionReason:'unresolved'};try{localStorage.removeItem(KEY)}catch{}}
